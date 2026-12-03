using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Routing.Dtos;
using FBus.Api.Features.Routing.Services;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Features.Bookings;
using FBus.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Routing;

[Collection(PostgresCollection.Name)]
public sealed class RoutingIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly DateTimeOffset BaseNow = new(2031, 6, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres = postgres;
    private readonly List<Guid> _createdStopIds = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_createdStopIds.Count == 0)
        {
            return;
        }

        await using var db = _postgres.CreateDbContext();
        await db.StopRoutes.Where(r => _createdStopIds.Contains(r.StopId)).ExecuteDeleteAsync();
        await db.Stops.Where(s => _createdStopIds.Contains(s.Id)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Refresh_WithoutToken_Returns401()
    {
        await using var factory = CreateFactory(new FakeRouteProvider());
        using var client = factory.CreateClient();

        var resp = await client.PostAsync($"/api/v1/admin/stops/{Guid.NewGuid()}/route/refresh", null);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task Refresh_NonAdmin_Returns403(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = CreateFactory(new FakeRouteProvider());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var resp = await client.PostAsync($"/api/v1/admin/stops/{Guid.NewGuid()}/route/refresh", null);

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task Refresh_UnknownStop_Returns404()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = CreateFactory(new FakeRouteProvider());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var resp = await client.PostAsync($"/api/v1/admin/stops/{Guid.NewGuid()}/route/refresh", null);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task Refresh_CampusStopOrNoCoordinates_Returns400()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var noCoordStop = await SeedStopAsync(isCampus: false, lat: null, lng: null);

        await using var factory = CreateFactory(new FakeRouteProvider());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var campusResp = await client.PostAsync($"/api/v1/admin/stops/{StopConfiguration.FptuHcmId}/route/refresh", null);
        Assert.Equal(HttpStatusCode.BadRequest, campusResp.StatusCode);
        await AssertErrorEnvelopeAsync(campusResp, ErrorCodes.ValidationError);

        var noCoordResp = await client.PostAsync($"/api/v1/admin/stops/{noCoordStop.Id}/route/refresh", null);
        Assert.Equal(HttpStatusCode.BadRequest, noCoordResp.StatusCode);
        await AssertErrorEnvelopeAsync(noCoordResp, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task Refresh_Success_StoresRouteAndReplacesOldOne()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await SeedStopAsync(isCampus: true, lat: 10.841, lng: 106.809);
        var stop = await SeedStopAsync(isCampus: false, lat: 10.875, lng: 106.801);
        var fakeProvider = new FakeRouteProvider
        {
            NextResult = new RouteResult(3500, 600, [[106.801, 10.875], [106.809, 10.841]]),
        };

        await using var factory = CreateFactory(fakeProvider);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var res1 = await client.PostAsync($"/api/v1/admin/stops/{stop.Id}/route/refresh", null);
        Assert.Equal(HttpStatusCode.OK, res1.StatusCode);
        var body1 = (await res1.Content.ReadFromJsonAsync<ApiResponse<StopRouteResponse>>(JsonOptions))!.Data;
        Assert.Equal(stop.Id, body1.StopId);
        Assert.Equal(3500, body1.DistanceMeters);
        Assert.Equal(600, body1.DurationSeconds);
        Assert.Equal(2, body1.Geometry.Count);
        Assert.Equal(BaseNow, body1.ComputedAt);

        fakeProvider.NextResult = new RouteResult(4200, 780, [[106.801, 10.875], [106.805, 10.855], [106.809, 10.841]]);
        var res2 = await client.PostAsync($"/api/v1/admin/stops/{stop.Id}/route/refresh", null);
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
        var body2 = (await res2.Content.ReadFromJsonAsync<ApiResponse<StopRouteResponse>>(JsonOptions))!.Data;
        Assert.Equal(4200, body2.DistanceMeters);
        Assert.Equal(780, body2.DurationSeconds);
        Assert.Equal(3, body2.Geometry.Count);

        await using var db = _postgres.CreateDbContext();
        Assert.Equal(1, await db.StopRoutes.CountAsync(r => r.StopId == stop.Id));
    }

    [Fact]
    public async Task Refresh_ProviderUnavailable_Returns503()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await SeedStopAsync(isCampus: true, lat: 10.841, lng: 106.809);
        var stop = await SeedStopAsync(isCampus: false, lat: 10.875, lng: 106.801);
        var fakeProvider = new FakeRouteProvider { ShouldThrow = true };

        await using var factory = CreateFactory(fakeProvider);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var resp = await client.PostAsync($"/api/v1/admin/stops/{stop.Id}/route/refresh", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.ServiceUnavailable);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task GetStopRoutes_ReturnsStoredRoutesForAllRoles(UserRole role)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var viewer = await SeedUserAsync(role);
        await SeedStopAsync(isCampus: true, lat: 10.841, lng: 106.809);
        var stop = await SeedStopAsync(isCampus: false, lat: 10.875, lng: 106.801);

        await using var factory = CreateFactory(new FakeRouteProvider());
        using var adminClient = factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(adminClient, admin.Email));
        var refresh = await adminClient.PostAsync($"/api/v1/admin/stops/{stop.Id}/route/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        using var viewerClient = factory.CreateClient();
        viewerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(viewerClient, viewer.Email));
        var resp = await viewerClient.GetAsync("/api/v1/stops/routes");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var list = (await resp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<StopRouteResponse>>>(JsonOptions))!.Data;
        var route = Assert.Single(list, r => r.StopId == stop.Id);
        Assert.Equal(3500, route.DistanceMeters);
        Assert.Equal(600, route.DurationSeconds);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(FakeRouteProvider provider)
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        return new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime)
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IRouteProvider>();
                    services.AddSingleton<IRouteProvider>(provider);
                });
            });
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"routing.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Routing {role}",
            Role = role,
            CreatedAt = BaseNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Stop> SeedStopAsync(bool isCampus, double? lat, double? lng)
    {
        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"RT_{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            Name = "Trạm test routing",
            IsCampus = isCampus,
            IsActive = true,
            Latitude = lat,
            Longitude = lng,
        };

        await using var db = _postgres.CreateDbContext();
        db.Stops.Add(stop);
        await db.SaveChangesAsync();
        _createdStopIds.Add(stop.Id);
        return stop;
    }

    private static async Task<string> DevLoginTokenAsync(HttpClient client, string email)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(email));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        return body!.Data.AccessToken;
    }

    private static async Task AssertErrorEnvelopeAsync(HttpResponseMessage response, string expectedCode)
    {
        var raw = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(JsonOptions);
        Assert.NotNull(raw);
        Assert.False(raw.Success);
        Assert.Equal(expectedCode, raw.Error.Code);
        Assert.False(string.IsNullOrWhiteSpace(raw.Error.Message));
    }

    private sealed class FakeRouteProvider : IRouteProvider
    {
        public bool ShouldThrow { get; set; }
        public RouteResult NextResult { get; set; } =
            new(3500, 600, [[106.801, 10.875], [106.809, 10.841]]);

        public Task<RouteResult> GetRouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default) =>
            ShouldThrow
                ? throw new RouteProviderUnavailableException("Simulated outage")
                : Task.FromResult(NextResult);
    }
}

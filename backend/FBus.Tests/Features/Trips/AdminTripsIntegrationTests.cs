using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Trips;

[Collection(PostgresCollection.Name)]
public sealed class AdminTripsIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;
    private readonly List<Guid> _createdStopIds = [];
    private readonly List<Guid> _createdVehicleIds = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = _postgres.CreateDbContext();
        if (_createdVehicleIds.Count > 0)
        {
            await db.Trips.Where(t => t.VehicleId.HasValue && _createdVehicleIds.Contains(t.VehicleId.Value)).ExecuteDeleteAsync();
            await db.Vehicles.Where(v => _createdVehicleIds.Contains(v.Id)).ExecuteDeleteAsync();
        }

        if (_createdStopIds.Count > 0)
        {
            await db.Stops.Where(s => _createdStopIds.Contains(s.Id)).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task CreateTrip_WithoutToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var request = BuildValidRequest(ValidDeparture(factory.TimeProvider.GetUtcNow()));
        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task CreateTrip_NonAdminRole_Returns403ForbiddenRoleEnvelope(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var request = BuildValidRequest(ValidDeparture(factory.TimeProvider.GetUtcNow()));
        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CreateTrip_ValidToCampusAndFromCampus_Returns201WithOpenSeatsAndUniqueCodes()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var ktxVehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId);
        var vinhomesVehicle = await SeedVehicleAsync(StopConfiguration.VinhomesId);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var serviceDate = new DateOnly(2027, 4, 15);
        var departureTo = new DateTimeOffset(2027, 4, 15, 6, 15, 0, TimeSpan.FromHours(7));
        var departureFrom = new DateTimeOffset(2027, 4, 15, 17, 30, 0, TimeSpan.FromHours(7));

        var toCampusReq = new CreateTripRequest
        {
            ServiceDate = serviceDate,
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.KtxDhqgId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departureTo,
            VehicleId = ktxVehicle.Id,
            Capacity = 45,
            VehicleLabel = "F-Bus 01 (51B-123.45)",
            PublishNow = true,
        };

        var fromCampusReq = new CreateTripRequest
        {
            ServiceDate = serviceDate,
            SlotKey = "SLOT_4_EVENING",
            Direction = TripDirection.FROM_CAMPUS,
            OriginStopId = StopConfiguration.FptuHcmId,
            DestinationStopId = StopConfiguration.VinhomesId,
            DepartureTime = departureFrom,
            VehicleId = vinhomesVehicle.Id,
            Capacity = 30,
            VehicleLabel = "  ",
            PublishNow = true,
        };

        var res1 = await client.PostAsJsonAsync("/api/v1/admin/trips", toCampusReq, JsonOptions);
        var res2 = await client.PostAsJsonAsync("/api/v1/admin/trips", fromCampusReq, JsonOptions);

        Assert.Equal(HttpStatusCode.Created, res1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, res2.StatusCode);

        var body1 = await res1.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions);
        var body2 = await res2.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions);
        Assert.NotNull(body1);
        Assert.NotNull(body2);
        Assert.True(body1.Success);
        Assert.True(body2.Success);

        var trip1 = body1.Data;
        Assert.StartsWith("FB-20270415-", trip1.TripCode);
        Assert.NotEqual(trip1.TripCode, body2.Data.TripCode);
        Assert.Equal(TripStatus.OPEN, trip1.Status);
        Assert.Equal(45, trip1.Capacity);
        Assert.Equal(45, trip1.AvailableSeats);
        Assert.Equal(0, trip1.WaitlistCount);
        Assert.Equal(StopConfiguration.KtxDhqgId, trip1.OriginStop.Id);
        Assert.Equal(StopConfiguration.FptuHcmId, trip1.DestinationStop.Id);
        Assert.Equal("F-Bus 01 (51B-123.45)", trip1.VehicleLabel);
        Assert.NotNull(trip1.Vehicle);
        Assert.Equal(ktxVehicle.Id, trip1.Vehicle.Id);
        Assert.Contains(vinhomesVehicle.LicensePlate, body2.Data.VehicleLabel);

        await using var db = _postgres.CreateDbContext();
        var saved = await db.Trips.SingleAsync(t => t.Id == trip1.Id);
        Assert.Equal(TripStatus.OPEN, saved.Status);
        Assert.Equal(45, saved.AvailableSeats);
        Assert.Equal(1, saved.NextQueueSeq);
        Assert.Equal(admin.Id, saved.CreatedBy);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task CreateTrip_CapacityLessThanOne_Returns400ValidationError(int capacity)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var request = BuildValidRequest(ValidDeparture(factory.TimeProvider.GetUtcNow()), capacity: capacity);
        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateTrip_DepartureTimeNotInFuture_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var now = factory.TimeProvider.GetUtcNow();

        // Bằng now ⇒ 400
        var equalNowRes = await client.PostAsJsonAsync("/api/v1/admin/trips", BuildValidRequest(now), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, equalNowRes.StatusCode);
        await AssertErrorEnvelopeAsync(equalNowRes, ErrorCodes.ValidationError);

        // Quá khứ ⇒ 400
        var pastRes = await client.PostAsJsonAsync("/api/v1/admin/trips", BuildValidRequest(now.AddMinutes(-5)), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, pastRes.StatusCode);
        await AssertErrorEnvelopeAsync(pastRes, ErrorCodes.ValidationError);

        // Giả lập thời gian trôi qua giờ khởi hành dự kiến bằng FakeTimeProvider (vẫn trong hạn JWT 60p) ⇒ 400
        var scheduled = now.AddMinutes(15);
        factory.TimeProvider.Advance(TimeSpan.FromMinutes(20));
        var afterAdvanceRes = await client.PostAsJsonAsync("/api/v1/admin/trips", BuildValidRequest(scheduled), JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, afterAdvanceRes.StatusCode);
        await AssertErrorEnvelopeAsync(afterAdvanceRes, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateTrip_SameOriginAndDestination_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var request = BuildValidRequest(
            ValidDeparture(factory.TimeProvider.GetUtcNow()),
            originStopId: StopConfiguration.FptuHcmId,
            destinationStopId: StopConfiguration.FptuHcmId);

        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateTrip_DirectionMismatchWithCampus_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var departure = ValidDeparture(factory.TimeProvider.GetUtcNow());

        // TO_CAMPUS nhưng điểm đầu lại là campus
        var wrongTo1 = BuildValidRequest(
            departure,
            direction: TripDirection.TO_CAMPUS,
            originStopId: StopConfiguration.FptuHcmId,
            destinationStopId: StopConfiguration.KtxDhqgId);
        // TO_CAMPUS nhưng cả 2 đều không phải campus
        var wrongTo2 = BuildValidRequest(
            departure,
            direction: TripDirection.TO_CAMPUS,
            originStopId: StopConfiguration.VinhomesId,
            destinationStopId: StopConfiguration.KtxDhqgId);
        // FROM_CAMPUS nhưng điểm cuối lại là campus
        var wrongFrom1 = BuildValidRequest(
            departure,
            direction: TripDirection.FROM_CAMPUS,
            originStopId: StopConfiguration.KtxDhqgId,
            destinationStopId: StopConfiguration.FptuHcmId);
        // FROM_CAMPUS nhưng cả 2 đều không phải campus
        var wrongFrom2 = BuildValidRequest(
            departure,
            direction: TripDirection.FROM_CAMPUS,
            originStopId: StopConfiguration.VinhomesId,
            destinationStopId: StopConfiguration.KtxDhqgId);

        foreach (var badReq in new[] { wrongTo1, wrongTo2, wrongFrom1, wrongFrom2 })
        {
            var res = await client.PostAsJsonAsync("/api/v1/admin/trips", badReq, JsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            await AssertErrorEnvelopeAsync(res, ErrorCodes.ValidationError);
        }
    }

    [Fact]
    public async Task CreateTrip_NonExistentStop_Returns404ResourceNotFound()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var request = BuildValidRequest(
            ValidDeparture(factory.TimeProvider.GetUtcNow()),
            originStopId: Guid.NewGuid(),
            destinationStopId: StopConfiguration.FptuHcmId);

        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task CreateTrip_InactiveStop_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var inactiveStop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"INACT_{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            Name = "Trạm Ngưng Hoạt Động",
            IsCampus = false,
            IsActive = false,
        };
        await using (var db = _postgres.CreateDbContext())
        {
            db.Stops.Add(inactiveStop);
            await db.SaveChangesAsync();
            _createdStopIds.Add(inactiveStop.Id);
        }

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var request = BuildValidRequest(
            ValidDeparture(factory.TimeProvider.GetUtcNow()),
            originStopId: inactiveStop.Id,
            destinationStopId: StopConfiguration.FptuHcmId);

        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateTrip_EmptyBody_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData("SLOT_0620")]
    [InlineData("__CUSTOM__")]
    [InlineData("slot_1_morning")]
    public async Task CreateTrip_UnknownSlotKey_Returns400ValidationError(string slotKey)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var request = BuildValidRequest(ValidDeparture(factory.TimeProvider.GetUtcNow()), slotKey: slotKey);
        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    // Khung giờ xuất phát hợp lệ (giờ VN, gồm 2 biên) — viết tay theo BR-03, không suy ra từ code.
    public static TheoryData<string, TripDirection, string, string> DepartureWindows => new()
    {
        { "SLOT_1_MORNING", TripDirection.TO_CAMPUS, "05:30", "06:30" },
        { "SLOT_2_MORNING", TripDirection.TO_CAMPUS, "08:00", "09:00" },
        { "SLOT_3_AFTERNOON", TripDirection.TO_CAMPUS, "11:00", "12:00" },
        { "SLOT_4_EVENING", TripDirection.TO_CAMPUS, "13:30", "14:30" },
        { "SLOT_1_MORNING", TripDirection.FROM_CAMPUS, "09:30", "10:15" },
        { "SLOT_2_MORNING", TripDirection.FROM_CAMPUS, "12:00", "12:45" },
        { "SLOT_3_AFTERNOON", TripDirection.FROM_CAMPUS, "15:00", "15:45" },
        { "SLOT_4_EVENING", TripDirection.FROM_CAMPUS, "17:30", "18:15" },
    };

    [Theory]
    [MemberData(nameof(DepartureWindows))]
    public async Task CreateTrip_DepartureAtWindowBoundaries_Returns201(
        string slotKey, TripDirection direction, string from, string to)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));
        var now = factory.TimeProvider.GetUtcNow();

        foreach (var clock in new[] { from, to })
        {
            var vehicle = await SeedVehicleAsync();
            var request = BuildValidRequest(ValidDeparture(now, clock), direction, slotKey: slotKey, vehicleId: vehicle.Id);
            var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
    }

    [Theory]
    [MemberData(nameof(DepartureWindows))]
    public async Task CreateTrip_DepartureOneMinuteOutsideWindow_Returns400ValidationError(
        string slotKey, TripDirection direction, string from, string to)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));
        var now = factory.TimeProvider.GetUtcNow();

        var tooEarly = TimeOnly.Parse(from).AddMinutes(-1).ToString("HH:mm");
        var tooLate = TimeOnly.Parse(to).AddMinutes(1).ToString("HH:mm");
        foreach (var clock in new[] { tooEarly, tooLate })
        {
            var request = BuildValidRequest(ValidDeparture(now, clock), direction, slotKey: slotKey);
            var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
        }
    }

    [Fact]
    public async Task CreateTrip_DepartureSentInUtc_IsCheckedInVietnamTime()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        // 06:00 giờ VN = 23:00 UTC hôm trước: nếu so theo UTC thì sẽ bị từ chối nhầm.
        var vehicle = await SeedVehicleAsync();
        var vn = ValidDeparture(factory.TimeProvider.GetUtcNow(), "06:00");
        var request = BuildValidRequest(vn, vehicleId: vehicle.Id) with { DepartureTime = vn.ToUniversalTime() };

        var response = await client.PostAsJsonAsync("/api/v1/admin/trips", request, JsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Giờ khởi hành hợp lệ cho SLOT_1_MORNING/TO_CAMPUS: 2 ngày sau (theo ngày VN), mặc định 06:00 giờ VN.</summary>
    private static DateTimeOffset ValidDeparture(DateTimeOffset nowUtc, string clock = "06:00")
    {
        var vnOffset = TimeSpan.FromHours(7);
        var date = DateOnly.FromDateTime(nowUtc.ToOffset(vnOffset).DateTime).AddDays(2);
        return new DateTimeOffset(date.ToDateTime(TimeOnly.Parse(clock)), vnOffset);
    }

    private static CreateTripRequest BuildValidRequest(
        DateTimeOffset departureTime,
        TripDirection direction = TripDirection.TO_CAMPUS,
        Guid? originStopId = null,
        Guid? destinationStopId = null,
        int capacity = 45,
        string slotKey = "SLOT_1_MORNING",
        Guid? vehicleId = null,
        bool publishNow = true)
    {
        var resolvedOrigin = originStopId ?? (direction == TripDirection.TO_CAMPUS ? StopConfiguration.KtxDhqgId : StopConfiguration.FptuHcmId);
        var resolvedDest = destinationStopId ?? (direction == TripDirection.TO_CAMPUS ? StopConfiguration.FptuHcmId : StopConfiguration.KtxDhqgId);

        return new CreateTripRequest
        {
            ServiceDate = DateOnly.FromDateTime(departureTime.Date),
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = resolvedOrigin,
            DestinationStopId = resolvedDest,
            DepartureTime = departureTime,
            VehicleId = vehicleId ?? Guid.NewGuid(),
            Capacity = capacity,
            VehicleLabel = "F-Bus 01",
            PublishNow = publishNow,
        };
    }

    private async Task<Vehicle> SeedVehicleAsync(Guid? assignedStopId = null, int capacity = 45, bool isActive = true)
    {
        var vehicle = new Vehicle
        {
            Id = Guid.NewGuid(),
            Name = $"Test Bus {Guid.NewGuid():N}"[..20],
            LicensePlate = $"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}",
            Color = "Cam",
            Capacity = capacity,
            AssignedStopId = assignedStopId,
            IsActive = isActive,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();
        _createdVehicleIds.Add(vehicle.Id);
        return vehicle;
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"admin.trips.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static async Task<string> DevLoginTokenAsync(HttpClient client, string email)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(email));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(body);
        return body.Data.AccessToken;
    }

    private static async Task AssertErrorEnvelopeAsync(HttpResponseMessage response, string expectedCode)
    {
        var raw = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        var error = root.GetProperty("error");
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }
}

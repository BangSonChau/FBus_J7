using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Bookings;

[Collection(PostgresCollection.Name)]
public sealed class MyBookingsIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task GetMyBookings_WithoutTokenOrInvalidToken_Returns401Unauthorized()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var noToken = await client.GetAsync("/api/v1/bookings/my");
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        await AssertErrorEnvelopeAsync(noToken, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        var badToken = await client.GetAsync("/api/v1/bookings/my");
        Assert.Equal(HttpStatusCode.Unauthorized, badToken.StatusCode);
        await AssertErrorEnvelopeAsync(badToken, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task GetMyBookings_NonStudentRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var response = await client.GetAsync("/api/v1/bookings/my");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Theory]
    [InlineData("/api/v1/bookings/my?statusGroup=INVALID")]
    [InlineData("/api/v1/bookings/my?statusGroup=CONFIRMED")]
    public async Task GetMyBookings_InvalidStatusGroup_Returns400ValidationError(string url)
    {
        var student = await SeedUserAsync(UserRole.STUDENT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task GetMyBookings_FiltersByOwnerAndStatusGroup_AndIncludesTripInfo()
    {
        var now = new DateTimeOffset(2027, 6, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var otherStudent = await SeedUserAsync(UserRole.STUDENT);

        var confirmedTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 5), "SLOT_1_MORNING", new DateTimeOffset(2027, 6, 5, 6, 30, 0, VietnamOffset));
        var waitlistedTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 6), "SLOT_2_MORNING", new DateTimeOffset(2027, 6, 6, 9, 30, 0, VietnamOffset));
        var cancelledTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 7), "SLOT_3_AFTERNOON", new DateTimeOffset(2027, 6, 7, 13, 30, 0, VietnamOffset));
        var boardedTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 5, 20), "SLOT_1_MORNING", new DateTimeOffset(2027, 5, 20, 6, 30, 0, VietnamOffset), TripStatus.COMPLETED);
        var expiredTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 5, 21), "SLOT_1_MORNING", new DateTimeOffset(2027, 5, 21, 6, 30, 0, VietnamOffset), TripStatus.LOCKED);
        var noShowTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 5, 22), "SLOT_1_MORNING", new DateTimeOffset(2027, 5, 22, 6, 30, 0, VietnamOffset), TripStatus.COMPLETED);

        await SeedBookingAsync(confirmedTrip, student.Id, BookingStatus.CONFIRMED);
        await SeedBookingAsync(waitlistedTrip, student.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        await SeedBookingAsync(cancelledTrip, student.Id, BookingStatus.CANCELLED);
        await SeedBookingAsync(boardedTrip, student.Id, BookingStatus.BOARDED);
        await SeedBookingAsync(expiredTrip, student.Id, BookingStatus.EXPIRED);
        await SeedBookingAsync(noShowTrip, student.Id, BookingStatus.NO_SHOW);
        await SeedBookingAsync(confirmedTrip, otherStudent.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var allResp = await client.GetAsync("/api/v1/bookings/my");
        Assert.Equal(HttpStatusCode.OK, allResp.StatusCode);
        var all = (await allResp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;
        Assert.Equal(6, all.Count);
        Assert.All(all, b => Assert.NotNull(b.Trip.OriginStop.Code));
        Assert.All(all, b => Assert.NotNull(b.Trip.DestinationStop.Code));

        var activeResp = await client.GetAsync("/api/v1/bookings/my?statusGroup=ACTIVE");
        Assert.Equal(HttpStatusCode.OK, activeResp.StatusCode);
        var active = (await activeResp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;
        Assert.Equal(2, active.Count);
        Assert.All(active, b => Assert.True(b.Status is BookingStatus.CONFIRMED or BookingStatus.WAITLISTED));

        var historyResp = await client.GetAsync("/api/v1/bookings/my?statusGroup=HISTORY");
        Assert.Equal(HttpStatusCode.OK, historyResp.StatusCode);
        var history = (await historyResp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;
        Assert.Equal(4, history.Count);
        Assert.All(history, b => Assert.True(b.Status is not BookingStatus.CONFIRMED and not BookingStatus.WAITLISTED));
    }

    [Fact]
    public async Task GetMyBookings_WaitlistPosition_CalculatedDynamically()
    {
        var now = new DateTimeOffset(2027, 6, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var s1 = await SeedUserAsync(UserRole.STUDENT);
        var s2 = await SeedUserAsync(UserRole.STUDENT);
        var s3 = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 10), "SLOT_1_MORNING", new DateTimeOffset(2027, 6, 10, 6, 30, 0, VietnamOffset));

        await SeedBookingAsync(trip, s1.Id, BookingStatus.CANCELLED, queueSeq: 1);
        await SeedBookingAsync(trip, s2.Id, BookingStatus.WAITLISTED, queueSeq: 2);
        await SeedBookingAsync(trip, s3.Id, BookingStatus.WAITLISTED, queueSeq: 5);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, s3.Email));

        var resp = await client.GetAsync("/api/v1/bookings/my?statusGroup=ACTIVE");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var bookings = (await resp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;

        var myBooking = Assert.Single(bookings);
        Assert.Equal(BookingStatus.WAITLISTED, myBooking.Status);
        Assert.Equal(2, myBooking.WaitlistPosition);
    }

    [Fact]
    public async Task GetMyBookings_CanCancel_ReflectsTMinus12HoursBoundaryWithFakeTimeProvider()
    {
        var departure = new DateTimeOffset(2027, 7, 1, 18, 0, 0, VietnamOffset);
        var beforeCutoff = departure.AddHours(-12).AddMinutes(-1);
        var atCutoff = departure.AddHours(-12);

        var fakeTime = new FakeTimeProvider(beforeCutoff);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 7, 1), "SLOT_4_EVENING", departure);

        await SeedBookingAsync(trip, student.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var beforeResp = await client.GetAsync("/api/v1/bookings/my");
        Assert.Equal(HttpStatusCode.OK, beforeResp.StatusCode);
        var beforeList = (await beforeResp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;
        Assert.True(Assert.Single(beforeList).CanCancel);

        fakeTime.SetUtcNow(atCutoff.ToUniversalTime());

        var atResp = await client.GetAsync("/api/v1/bookings/my");
        Assert.Equal(HttpStatusCode.OK, atResp.StatusCode);
        var atList = (await atResp.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;
        Assert.False(Assert.Single(atList).CanCancel);
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"MyBookings Test {role}",
            Role = role,
            StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync(
        Guid createdBy,
        DateOnly serviceDate,
        string slotKey,
        DateTimeOffset departureTime,
        TripStatus status = TripStatus.OPEN)
    {
        await using var db = _postgres.CreateDbContext();
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = serviceDate,
            SlotKey = slotKey,
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.VinhomesId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departureTime.ToUniversalTime(),
            Capacity = 45,
            AvailableSeats = 45,
            Status = status,
            CreatedBy = createdBy,
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task SeedBookingAsync(Trip trip, Guid studentId, BookingStatus status, int? queueSeq = null)
    {
        await using var db = _postgres.CreateDbContext();
        db.Bookings.Add(new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = status,
            QueueSeq = queueSeq,
        });
        await db.SaveChangesAsync();
    }

    private static async Task<string> DevLoginTokenAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(email));
        response.EnsureSuccessStatusCode();
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        return envelope!.Data.AccessToken;
    }

    private static async Task AssertErrorEnvelopeAsync(HttpResponseMessage response, string expectedCode)
    {
        var envelope = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.False(envelope.Success);
        Assert.Equal(expectedCode, envelope.Error.Code);
        Assert.False(string.IsNullOrWhiteSpace(envelope.Error.Message));
    }
}

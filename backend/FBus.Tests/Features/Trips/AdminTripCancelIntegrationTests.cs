using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Trips;

[Collection(PostgresCollection.Name)]
public sealed class AdminTripCancelIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task CancelTrip_WithoutToken_Returns401Unauthorized()
    {
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{Guid.NewGuid()}/cancel",
            new CancelTripRequest { Reason = "Mưa bão" },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task CancelTrip_NonAdminRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{Guid.NewGuid()}/cancel",
            new CancelTripRequest { Reason = "Mưa bão" },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CancelTrip_NotFound_Returns404ResourceNotFound()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{Guid.NewGuid()}/cancel",
            new CancelTripRequest { Reason = "Không tồn tại" },
            JsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CancelTrip_MissingOrBlankReason_Returns400ValidationError(string? reason)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 1), TripStatus.OPEN);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}/cancel",
            new CancelTripRequest { Reason = reason },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CancelTrip_ReasonTooLong_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 1), TripStatus.OPEN);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}/cancel",
            new CancelTripRequest { Reason = new string('x', 501) },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(TripStatus.DRAFT)]
    [InlineData(TripStatus.COMPLETED)]
    [InlineData(TripStatus.CANCELLED)]
    public async Task CancelTrip_DraftCompletedOrCancelled_Returns409InvalidStateTransition(TripStatus status)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 2), status);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}/cancel",
            new CancelTripRequest { Reason = "Thử hủy chuyến đã xong" },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task CancelTrip_OpenTrip_CancelsActiveBookingsNotifiesStudentsAndAllowsRebookingSameSlot()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var confirmedStudent = await SeedUserAsync(UserRole.STUDENT);
        var waitlistedStudent = await SeedUserAsync(UserRole.STUDENT);
        var alreadyCancelledStudent = await SeedUserAsync(UserRole.STUDENT);

        var serviceDate = new DateOnly(2027, 6, 5);
        var cancelledTrip = await SeedTripAsync(admin.Id, serviceDate, TripStatus.OPEN, departureClock: "06:15");
        var alternativeTrip = await SeedTripAsync(admin.Id, serviceDate, TripStatus.OPEN, departureClock: "06:30");

        var confirmedBooking = await SeedBookingAsync(cancelledTrip, confirmedStudent.Id, BookingStatus.CONFIRMED);
        var waitlistedBooking = await SeedBookingAsync(cancelledTrip, waitlistedStudent.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        await SeedBookingAsync(cancelledTrip, alreadyCancelledStudent.Id, BookingStatus.CANCELLED);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        var now = new DateTimeOffset(2027, 6, 1, 9, 0, 0, VietnamOffset).ToUniversalTime();
        factory.TimeProvider.SetUtcNow(now);

        using var adminClient = factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(adminClient, admin.Email));

        var reason = "Điều chỉnh lịch xe do mưa bão";
        var cancelRes = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/trips/{cancelledTrip.Id}/cancel",
            new CancelTripRequest { Reason = reason },
            JsonOptions);

        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);
        var body = await cancelRes.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(TripStatus.CANCELLED, body.Data.Status);
        Assert.Equal(0, body.Data.WaitlistCount);

        await using var db = _postgres.CreateDbContext();
        var tripEntity = await db.Trips.SingleAsync(t => t.Id == cancelledTrip.Id);
        Assert.Equal(TripStatus.CANCELLED, tripEntity.Status);
        Assert.Equal(now, tripEntity.UpdatedAt);

        var b1 = await db.Bookings.SingleAsync(b => b.Id == confirmedBooking.Id);
        var b2 = await db.Bookings.SingleAsync(b => b.Id == waitlistedBooking.Id);
        Assert.Equal(BookingStatus.CANCELLED, b1.Status);
        Assert.Equal(now, b1.CancelledAt);
        Assert.Equal(BookingStatus.CANCELLED, b2.Status);
        Assert.Equal(now, b2.CancelledAt);

        Assert.False(await db.NoShowViolations.AnyAsync(v => v.TripId == cancelledTrip.Id));

        var notifications = await db.Notifications
            .Where(n => n.RelatedTripId == cancelledTrip.Id)
            .ToListAsync();
        Assert.Equal(2, notifications.Count);
        Assert.DoesNotContain(notifications, n => n.UserId == alreadyCancelledStudent.Id);
        Assert.All(notifications, n =>
        {
            Assert.Equal(NotificationType.TRIP_CANCELLED, n.Type);
            Assert.False(n.IsRead);
            Assert.InRange(n.Title.Length, 1, 150);
            Assert.InRange(n.Message.Length, 1, 500);
            Assert.Contains(reason, n.Message);
        });

        // Sinh viên bị hủy đặt lại được chuyến khác cùng slot, không bị SLOT_CONFLICT; đặt vào chuyến đã hủy bị từ chối.
        using var studentClient = factory.CreateClient();
        studentClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(studentClient, confirmedStudent.Email));

        var bookCancelledRes = await studentClient.PostAsJsonAsync(
            $"/api/v1/trips/{cancelledTrip.Id}/bookings",
            new CreateBookingRequest(false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bookCancelledRes.StatusCode);
        await AssertErrorEnvelopeAsync(bookCancelledRes, ErrorCodes.BookingWindowClosed);

        var rebookRes = await studentClient.PostAsJsonAsync(
            $"/api/v1/trips/{alternativeTrip.Id}/bookings",
            new CreateBookingRequest(false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, rebookRes.StatusCode);
    }

    [Theory]
    [InlineData(TripStatus.LOCKED)]
    [InlineData(TripStatus.BOARDING)]
    public async Task CancelTrip_LockedOrBoardingTrip_PreservesBoardedAndNoShowAndTruncatesReason(TripStatus status)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var boardedStudent = await SeedUserAsync(UserRole.STUDENT);
        var noShowStudent = await SeedUserAsync(UserRole.STUDENT);
        var confirmedStudent = await SeedUserAsync(UserRole.STUDENT);

        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 6, 8), status);
        var boardedBooking = await SeedBookingAsync(trip, boardedStudent.Id, BookingStatus.BOARDED);
        var noShowBooking = await SeedBookingAsync(trip, noShowStudent.Id, BookingStatus.NO_SHOW);
        var confirmedBooking = await SeedBookingAsync(trip, confirmedStudent.Id, BookingStatus.CONFIRMED);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var longReason = new string('C', 500);
        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}/cancel",
            new CancelTripRequest { Reason = longReason },
            JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.BOARDED, (await db.Bookings.SingleAsync(b => b.Id == boardedBooking.Id)).Status);
        Assert.Equal(BookingStatus.NO_SHOW, (await db.Bookings.SingleAsync(b => b.Id == noShowBooking.Id)).Status);
        Assert.Equal(BookingStatus.CANCELLED, (await db.Bookings.SingleAsync(b => b.Id == confirmedBooking.Id)).Status);

        var noti = await db.Notifications.SingleAsync(n => n.RelatedTripId == trip.Id);
        Assert.Equal(confirmedStudent.Id, noti.UserId);
        Assert.InRange(noti.Title.Length, 1, 150);
        Assert.Equal(500, noti.Message.Length);
        Assert.EndsWith("...", noti.Message);
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"cancel.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync(
        Guid creatorId,
        DateOnly serviceDate,
        TripStatus status,
        string departureClock = "06:15")
    {
        var departureLocal = new DateTimeOffset(serviceDate.ToDateTime(TimeOnly.Parse(departureClock)), VietnamOffset);
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{serviceDate:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            ServiceDate = serviceDate,
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.KtxDhqgId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departureLocal.ToUniversalTime(),
            Capacity = 40,
            AvailableSeats = 39,
            NextQueueSeq = 2,
            Status = status,
            CreatedBy = creatorId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Booking> SeedBookingAsync(
        Trip trip,
        Guid studentId,
        BookingStatus status,
        int? queueSeq = null)
    {
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = status,
            QueueSeq = queueSeq,
            BoardedAt = status == BookingStatus.BOARDED ? DateTimeOffset.UtcNow : null,
            CancelledAt = status == BookingStatus.CANCELLED ? DateTimeOffset.UtcNow : null,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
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
        var raw = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(raw);
        var root = raw.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        var error = root.GetProperty("error");
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }
}

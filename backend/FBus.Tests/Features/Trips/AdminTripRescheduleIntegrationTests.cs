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
public sealed class AdminTripRescheduleIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task RescheduleTrip_WithoutToken_Returns401Unauthorized()
    {
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{Guid.NewGuid()}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 30, 0, VietnamOffset),
                Reason = "Đổi giờ thử nghiệm",
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task RescheduleTrip_NonAdminRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{Guid.NewGuid()}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 30, 0, VietnamOffset),
                Reason = "Đổi giờ thử nghiệm",
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task RescheduleTrip_NotFound_Returns404ResourceNotFound()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{Guid.NewGuid()}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 30, 0, VietnamOffset),
                Reason = "Không tìm thấy chuyến",
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Theory]
    [InlineData(TripStatus.COMPLETED)]
    [InlineData(TripStatus.CANCELLED)]
    public async Task RescheduleTrip_CompletedOrCancelled_Returns409InvalidStateTransition(TripStatus status)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var serviceDate = new DateOnly(2027, 5, 10);
        var trip = await SeedTripAsync(
            admin.Id,
            serviceDate,
            new DateTimeOffset(2027, 5, 10, 6, 15, 0, VietnamOffset),
            status: status);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 30, 0, VietnamOffset),
                Reason = "Thử đổi giờ chuyến đã kết thúc",
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RescheduleTrip_MissingReason_Returns400ValidationError(string? reason)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var serviceDate = new DateOnly(2027, 5, 10);
        var trip = await SeedTripAsync(
            admin.Id,
            serviceDate,
            new DateTimeOffset(2027, 5, 10, 6, 15, 0, VietnamOffset));

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 30, 0, VietnamOffset),
                Reason = reason,
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task RescheduleTrip_ReasonTooLongOrMissingDeparture_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var serviceDate = new DateOnly(2027, 5, 10);
        var trip = await SeedTripAsync(
            admin.Id,
            serviceDate,
            new DateTimeOffset(2027, 5, 10, 6, 15, 0, VietnamOffset));

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var tooLongReason = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 30, 0, VietnamOffset),
                Reason = new string('a', 501),
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, tooLongReason.StatusCode);
        await AssertErrorEnvelopeAsync(tooLongReason, ErrorCodes.ValidationError);

        var missingDeparture = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = null,
                Reason = "Thiếu giờ mới",
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, missingDeparture.StatusCode);
        await AssertErrorEnvelopeAsync(missingDeparture, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task RescheduleTrip_PastDifferentDateOrOutsideWindow_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        factory.TimeProvider.SetUtcNow(new DateTimeOffset(2027, 5, 10, 5, 0, 0, VietnamOffset).ToUniversalTime());

        var serviceDate = new DateOnly(2027, 5, 10);
        var trip = await SeedTripAsync(
            admin.Id,
            serviceDate,
            new DateTimeOffset(2027, 5, 10, 6, 15, 0, VietnamOffset));

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        // Quá khứ (04:30 < 05:00)
        var pastRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 4, 30, 0, VietnamOffset),
                Reason = "Giờ quá khứ",
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, pastRes.StatusCode);
        await AssertErrorEnvelopeAsync(pastRes, ErrorCodes.ValidationError);

        // Khác ngày chạy (11/05 thay vì 10/05)
        var diffDateRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 11, 6, 30, 0, VietnamOffset),
                Reason = "Đổi sang ngày khác",
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, diffDateRes.StatusCode);
        await AssertErrorEnvelopeAsync(diffDateRes, ErrorCodes.ValidationError);

        // Ngoài khung SLOT_1_MORNING TO_CAMPUS (05:30–06:30): 06:31 bị từ chối
        var outsideWindowRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = new DateTimeOffset(2027, 5, 10, 6, 31, 0, VietnamOffset),
                Reason = "Ngoài khung giờ ca",
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, outsideWindowRes.StatusCode);
        await AssertErrorEnvelopeAsync(outsideWindowRes, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task RescheduleTrip_OpenTrip_ResetsReminderAndNotifiesActiveBookingsOnly()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var confirmedStudent = await SeedUserAsync(UserRole.STUDENT);
        var waitlistedStudent = await SeedUserAsync(UserRole.STUDENT);
        var cancelledStudent = await SeedUserAsync(UserRole.STUDENT);

        var serviceDate = new DateOnly(2027, 5, 12);
        var oldDeparture = new DateTimeOffset(2027, 5, 12, 6, 15, 0, VietnamOffset);
        var trip = await SeedTripAsync(
            admin.Id,
            serviceDate,
            oldDeparture,
            reminderSentAt: oldDeparture.AddMinutes(-45).ToUniversalTime());

        var confirmedBooking = await SeedBookingAsync(trip, confirmedStudent.Id, BookingStatus.CONFIRMED);
        var waitlistedBooking = await SeedBookingAsync(trip, waitlistedStudent.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        await SeedBookingAsync(trip, cancelledStudent.Id, BookingStatus.CANCELLED);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        factory.TimeProvider.SetUtcNow(new DateTimeOffset(2027, 5, 11, 10, 0, 0, VietnamOffset).ToUniversalTime());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var newDeparture = new DateTimeOffset(2027, 5, 12, 6, 30, 0, VietnamOffset);
        var reason = "Xe bảo trì nhẹ, lùi 15 phút";
        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = newDeparture.ToUniversalTime(),
                Reason = reason,
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions);
        Assert.NotNull(body);
        Assert.True(body.Success);
        Assert.Equal(newDeparture.ToUniversalTime(), body.Data.DepartureTime.ToUniversalTime());
        Assert.Equal(TripStatus.OPEN, body.Data.Status);
        Assert.Equal(1, body.Data.WaitlistCount);

        await using var db = _postgres.CreateDbContext();
        var updatedTrip = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(newDeparture.ToUniversalTime(), updatedTrip.DepartureTime.ToUniversalTime());
        Assert.Null(updatedTrip.ReminderSentAt);
        Assert.Equal(factory.TimeProvider.GetUtcNow(), updatedTrip.UpdatedAt);

        var notifications = await db.Notifications
            .Where(n => n.RelatedTripId == trip.Id)
            .ToListAsync();

        Assert.Equal(2, notifications.Count);
        Assert.DoesNotContain(notifications, n => n.UserId == cancelledStudent.Id);

        foreach (var noti in notifications)
        {
            Assert.Equal(NotificationType.TRIP_RESCHEDULED, noti.Type);
            Assert.False(noti.IsRead);
            Assert.InRange(noti.Title.Length, 1, 150);
            Assert.InRange(noti.Message.Length, 1, 500);
            Assert.Contains("06:15", noti.Message);
            Assert.Contains("06:30", noti.Message);
            Assert.Contains(reason, noti.Message);
        }

        Assert.Contains(notifications, n => n.UserId == confirmedStudent.Id && n.RelatedBookingId == confirmedBooking.Id);
        Assert.Contains(notifications, n => n.UserId == waitlistedStudent.Id && n.RelatedBookingId == waitlistedBooking.Id);
    }

    [Fact]
    public async Task RescheduleTrip_LockedTripWithLongReason_DoesNotReopenAndTruncatesMessage()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);

        var serviceDate = new DateOnly(2027, 5, 15);
        var oldDeparture = new DateTimeOffset(2027, 5, 15, 6, 0, 0, VietnamOffset);
        var trip = await SeedTripAsync(
            admin.Id,
            serviceDate,
            oldDeparture,
            status: TripStatus.LOCKED,
            reminderSentAt: oldDeparture.AddMinutes(-45).ToUniversalTime());
        await SeedBookingAsync(trip, student.Id, BookingStatus.CONFIRMED);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        factory.TimeProvider.SetUtcNow(new DateTimeOffset(2027, 5, 15, 4, 0, 0, VietnamOffset).ToUniversalTime());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var maxReason = new string('R', 500);
        var newDeparture = new DateTimeOffset(2027, 5, 15, 6, 25, 0, VietnamOffset);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{trip.Id}",
            new RescheduleTripRequest
            {
                DepartureTime = newDeparture,
                Reason = maxReason,
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(TripStatus.LOCKED, body.Data.Status);

        await using var db = _postgres.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(TripStatus.LOCKED, updated.Status);
        Assert.Null(updated.ReminderSentAt);

        var noti = await db.Notifications.SingleAsync(n => n.RelatedTripId == trip.Id);
        Assert.InRange(noti.Title.Length, 1, 150);
        Assert.Equal(500, noti.Message.Length);
        Assert.EndsWith("...", noti.Message);
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"reschedule.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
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
        DateTimeOffset departureLocal,
        TripStatus status = TripStatus.OPEN,
        DateTimeOffset? reminderSentAt = null)
    {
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
            ReminderSentAt = reminderSentAt,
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

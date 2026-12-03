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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Bookings;

[Collection(PostgresCollection.Name)]
public sealed class CancelBookingIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task CancelBooking_WithoutTokenOrInvalidToken_Returns401Unauthorized()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var noToken = await client.PostAsync($"/api/v1/bookings/{Guid.NewGuid()}/cancel", null);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        await AssertErrorEnvelopeAsync(noToken, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        var badToken = await client.PostAsync($"/api/v1/bookings/{Guid.NewGuid()}/cancel", null);
        Assert.Equal(HttpStatusCode.Unauthorized, badToken.StatusCode);
        await AssertErrorEnvelopeAsync(badToken, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task CancelBooking_NonStudentRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var response = await client.PostAsync($"/api/v1/bookings/{Guid.NewGuid()}/cancel", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CancelBooking_OtherStudentTicket_Returns403ForbiddenRole()
    {
        var now = new DateTimeOffset(2027, 8, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var owner = await SeedUserAsync(UserRole.STUDENT);
        var otherStudent = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 5), now.AddDays(4));
        var booking = await SeedBookingAsync(trip, owner.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, otherStudent.Email));

        var response = await client.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CancelBooking_NotFound_Returns404ResourceNotFound()
    {
        var student = await SeedUserAsync(UserRole.STUDENT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var response = await client.PostAsync($"/api/v1/bookings/{Guid.NewGuid()}/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Theory]
    [InlineData(BookingStatus.CANCELLED)]
    [InlineData(BookingStatus.EXPIRED)]
    [InlineData(BookingStatus.BOARDED)]
    [InlineData(BookingStatus.NO_SHOW)]
    public async Task CancelBooking_NonActiveStatus_Returns409InvalidStateTransition(BookingStatus status)
    {
        var now = new DateTimeOffset(2027, 8, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 5), now.AddDays(4));
        var booking = await SeedBookingAsync(trip, student.Id, status);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var response = await client.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task CancelBooking_AtOrAfterTMinus12Hours_OrLockedTrip_Returns422CancellationWindowClosed()
    {
        var departure = new DateTimeOffset(2027, 8, 10, 18, 0, 0, VietnamOffset);
        var atCutoff = departure.AddHours(-12);
        var fakeTime = new FakeTimeProvider(atCutoff);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);

        var openTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 10), departure, TripStatus.OPEN);
        var bookingAtCutoff = await SeedBookingAsync(openTrip, student.Id, BookingStatus.CONFIRMED);

        var lockedTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 12), departure.AddDays(2), TripStatus.LOCKED);
        var bookingLockedTrip = await SeedBookingAsync(lockedTrip, student.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var cutoffResp = await client.PostAsync($"/api/v1/bookings/{bookingAtCutoff.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cutoffResp.StatusCode);
        await AssertErrorEnvelopeAsync(cutoffResp, ErrorCodes.CancellationWindowClosed);

        var lockedResp = await client.PostAsync($"/api/v1/bookings/{bookingLockedTrip.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, lockedResp.StatusCode);
        await AssertErrorEnvelopeAsync(lockedResp, ErrorCodes.CancellationWindowClosed);
    }

    [Fact]
    public async Task CancelBooking_ConfirmedWithEmptyWaitlist_ReleasesSeatAndSetsCancelledAt()
    {
        var departure = new DateTimeOffset(2027, 8, 15, 6, 30, 0, VietnamOffset);
        var now = departure.AddHours(-13);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 15), departure, capacity: 2, availableSeats: 1);
        var booking = await SeedBookingAsync(trip, student.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var resp = await client.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var env = await resp.Content.ReadFromJsonAsync<ApiResponse<CancelBookingResponse>>(JsonOptions);
        Assert.NotNull(env);
        Assert.Equal(BookingStatus.CANCELLED, env.Data.Status);
        Assert.Equal(now.ToUniversalTime(), env.Data.CancelledAt);

        await using var db = _postgres.CreateDbContext();
        var updatedTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(2, updatedTrip.AvailableSeats);
    }

    [Fact]
    public async Task CancelBooking_Waitlisted_CancelsWithoutChangingAvailableSeats()
    {
        var departure = new DateTimeOffset(2027, 8, 16, 6, 30, 0, VietnamOffset);
        var now = departure.AddHours(-14);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 16), departure, capacity: 1, availableSeats: 0);
        var booking = await SeedBookingAsync(trip, student.Id, BookingStatus.WAITLISTED, queueSeq: 1);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var resp = await client.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        await using var db = _postgres.CreateDbContext();
        var updatedTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(0, updatedTrip.AvailableSeats);
    }

    [Fact]
    public async Task CancelBooking_ConfirmedWithWaitlist_SkipsBannedAndPromotesEligible_AndSupportsChainCancel_BR14_BR15_BR16()
    {
        var departure = new DateTimeOffset(2027, 8, 20, 6, 30, 0, VietnamOffset);
        var now = departure.AddHours(-20);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var holder = await SeedUserAsync(UserRole.STUDENT);
        var bannedWaiter = await SeedUserAsync(UserRole.STUDENT, bookingBannedUntil: now.AddDays(3).ToUniversalTime());
        var firstEligible = await SeedUserAsync(UserRole.STUDENT);
        var secondEligible = await SeedUserAsync(UserRole.STUDENT);

        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 20), departure, capacity: 1, availableSeats: 0, nextQueueSeq: 4);
        var holderBooking = await SeedBookingAsync(trip, holder.Id, BookingStatus.CONFIRMED);
        var bannedBooking = await SeedBookingAsync(trip, bannedWaiter.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        var firstEligibleBooking = await SeedBookingAsync(trip, firstEligible.Id, BookingStatus.WAITLISTED, queueSeq: 2);
        var secondEligibleBooking = await SeedBookingAsync(trip, secondEligible.Id, BookingStatus.WAITLISTED, queueSeq: 3);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);

        // 1. Holder cancels -> bannedWaiter (seq=1) is EXPIRED, firstEligible (seq=2) is promoted to CONFIRMED.
        using var holderClient = factory.CreateClient();
        holderClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(holderClient, holder.Email));

        var cancel1 = await holderClient.PostAsync($"/api/v1/bookings/{holderBooking.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel1.StatusCode);

        await using (var db = _postgres.CreateDbContext())
        {
            var dbTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
            Assert.Equal(0, dbTrip.AvailableSeats);

            var bBanned = await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bannedBooking.Id);
            Assert.Equal(BookingStatus.EXPIRED, bBanned.Status);

            var bFirst = await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == firstEligibleBooking.Id);
            Assert.Equal(BookingStatus.CONFIRMED, bFirst.Status);
            Assert.Null(bFirst.QueueSeq);

            var expiredNotif = await db.Notifications.AsNoTracking()
                .SingleAsync(n => n.UserId == bannedWaiter.Id && n.RelatedBookingId == bannedBooking.Id);
            Assert.Equal(NotificationType.WAITLIST_EXPIRED, expiredNotif.Type);

            var promotedNotif = await db.Notifications.AsNoTracking()
                .SingleAsync(n => n.UserId == firstEligible.Id && n.RelatedBookingId == firstEligibleBooking.Id);
            Assert.Equal(NotificationType.WAITLIST_PROMOTED, promotedNotif.Type);
        }

        // 2. Chain promotion (BR-15): firstEligible cancels before T-12h -> secondEligible (seq=3) is promoted to CONFIRMED.
        using var firstClient = factory.CreateClient();
        firstClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(firstClient, firstEligible.Email));

        var cancel2 = await firstClient.PostAsync($"/api/v1/bookings/{firstEligibleBooking.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel2.StatusCode);

        await using (var db = _postgres.CreateDbContext())
        {
            var dbTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
            Assert.Equal(0, dbTrip.AvailableSeats);

            var bSecond = await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == secondEligibleBooking.Id);
            Assert.Equal(BookingStatus.CONFIRMED, bSecond.Status);

            var secondNotif = await db.Notifications.AsNoTracking()
                .SingleAsync(n => n.UserId == secondEligible.Id && n.RelatedBookingId == secondEligibleBooking.Id);
            Assert.Equal(NotificationType.WAITLIST_PROMOTED, secondNotif.Type);
        }
    }

    [Fact]
    public async Task CancelBooking_AllWaitlistBanned_ExpiresAllAndReleasesSeat_BR16()
    {
        var departure = new DateTimeOffset(2027, 8, 25, 6, 30, 0, VietnamOffset);
        var now = departure.AddHours(-16);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var holder = await SeedUserAsync(UserRole.STUDENT);
        var bannedWaiter = await SeedUserAsync(UserRole.STUDENT, bookingBannedUntil: now.AddDays(2).ToUniversalTime());

        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 8, 25), departure, capacity: 1, availableSeats: 0, nextQueueSeq: 2);
        var holderBooking = await SeedBookingAsync(trip, holder.Id, BookingStatus.CONFIRMED);
        var bannedBooking = await SeedBookingAsync(trip, bannedWaiter.Id, BookingStatus.WAITLISTED, queueSeq: 1);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, holder.Email));

        var resp = await client.PostAsync($"/api/v1/bookings/{holderBooking.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        await using var db = _postgres.CreateDbContext();
        var dbTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(1, dbTrip.AvailableSeats);

        var bBanned = await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bannedBooking.Id);
        Assert.Equal(BookingStatus.EXPIRED, bBanned.Status);
    }

    private async Task<User> SeedUserAsync(UserRole role, DateTimeOffset? bookingBannedUntil = null)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Cancel Test {role}",
            Role = role,
            StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null,
            BookingBannedUntil = bookingBannedUntil,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync(
        Guid createdBy,
        DateOnly serviceDate,
        DateTimeOffset departureTime,
        TripStatus status = TripStatus.OPEN,
        int capacity = 45,
        int availableSeats = 45,
        int nextQueueSeq = 1)
    {
        await using var db = _postgres.CreateDbContext();
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = serviceDate,
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.VinhomesId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departureTime.ToUniversalTime(),
            Capacity = capacity,
            AvailableSeats = availableSeats,
            NextQueueSeq = nextQueueSeq,
            Status = status,
            CreatedBy = createdBy,
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Booking> SeedBookingAsync(Trip trip, Guid studentId, BookingStatus status, int? queueSeq = null)
    {
        await using var db = _postgres.CreateDbContext();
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
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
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

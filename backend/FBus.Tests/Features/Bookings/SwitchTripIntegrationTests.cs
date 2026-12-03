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
public sealed class SwitchTripIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // "Bây giờ" của mọi test; chuyến chạy 4 ngày sau ⇒ còn xa mốc T-12h và nằm trong 30 ngày.
    private static readonly DateTimeOffset Now = new(2028, 3, 1, 8, 0, 0, VietnamOffset);
    private static readonly DateOnly ServiceDate = new(2028, 3, 5);

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task SwitchTrip_WithoutTokenOrInvalidToken_Returns401Unauthorized()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        var url = $"/api/v1/bookings/{Guid.NewGuid()}/switch-trip";
        var body = new SwitchTripRequest(Guid.NewGuid());

        var anonymous = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertErrorEnvelopeAsync(anonymous, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        var bad = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        await AssertErrorEnvelopeAsync(bad, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task SwitchTrip_NonStudentRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, user);

        var response = await SwitchAsync(client, Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task SwitchTrip_OtherStudentTicket_Returns403ForbiddenRole()
    {
        var (_, source, target) = await SeedTripsAsync();
        var owner = await SeedUserAsync(UserRole.STUDENT);
        var other = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, owner.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, other);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task SwitchTrip_BannedStudent_Returns403BookingBanned()
    {
        var (_, source, target) = await SeedTripsAsync();
        var student = await SeedUserAsync(UserRole.STUDENT, bookingBannedUntil: Now.AddDays(3).ToUniversalTime());
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.BookingBanned);
    }

    [Fact]
    public async Task SwitchTrip_UnknownBookingOrTargetTrip_Returns404ResourceNotFound()
    {
        var (_, source, target) = await SeedTripsAsync();
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var noBooking = await SwitchAsync(client, Guid.NewGuid(), target.Id);
        var noTarget = await SwitchAsync(client, booking.Id, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, noBooking.StatusCode);
        await AssertErrorEnvelopeAsync(noBooking, ErrorCodes.ResourceNotFound);
        Assert.Equal(HttpStatusCode.NotFound, noTarget.StatusCode);
        await AssertErrorEnvelopeAsync(noTarget, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task SwitchTrip_TargetIsDraft_Returns404ResourceNotFound_AndKeepsOriginalTicket()
    {
        var (admin, source, _) = await SeedTripsAsync();
        var draftTarget = await SeedTripAsync(admin.Id, ServiceDate, Now.AddDays(4).AddHours(1), status: TripStatus.DRAFT);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, draftTarget.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
        await using var db = _postgres.CreateDbContext();
        var kept = await db.Bookings.SingleAsync(b => b.Id == booking.Id);
        Assert.Equal(source.Id, kept.TripId);
        Assert.Equal(BookingStatus.CONFIRMED, kept.Status);
    }

    [Fact]
    public async Task SwitchTrip_EmptyTargetOrSameTrip_Returns400ValidationError()
    {
        var (_, source, _) = await SeedTripsAsync();
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var empty = await SwitchAsync(client, booking.Id, Guid.Empty);
        var same = await SwitchAsync(client, booking.Id, source.Id);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        await AssertErrorEnvelopeAsync(empty, ErrorCodes.ValidationError);
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        await AssertErrorEnvelopeAsync(same, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData("date")]
    [InlineData("slot")]
    [InlineData("direction")]
    public async Task SwitchTrip_TargetInDifferentSlot_Returns400ValidationError(string differsBy)
    {
        var (admin, source, _) = await SeedTripsAsync();
        var other = differsBy switch
        {
            "date" => await SeedTripAsync(admin.Id, ServiceDate.AddDays(1), Now.AddDays(5)),
            "slot" => await SeedTripAsync(admin.Id, ServiceDate, Now.AddDays(4), slotKey: "SLOT_2_MORNING"),
            _ => await SeedTripAsync(admin.Id, ServiceDate, Now.AddDays(4), direction: TripDirection.FROM_CAMPUS),
        };
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, other.Id);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(BookingStatus.BOARDED)]
    [InlineData(BookingStatus.NO_SHOW)]
    [InlineData(BookingStatus.CANCELLED)]
    [InlineData(BookingStatus.EXPIRED)]
    public async Task SwitchTrip_NonActiveBooking_Returns409InvalidStateTransition(BookingStatus status)
    {
        var (_, source, target) = await SeedTripsAsync();
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, status);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task SwitchTrip_SourceAtTMinus12HoursOrLocked_Returns422CancellationWindowClosed()
    {
        var departure = Now.AddHours(12); // đúng mốc T-12h ⇒ đã chốt
        var (admin, source, target) = await SeedTripsAsync(sourceDeparture: departure);
        var lockedSource = await SeedTripAsync(admin.Id, ServiceDate, Now.AddDays(4), TripStatus.LOCKED);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var atCutoff = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        var otherStudent = await SeedUserAsync(UserRole.STUDENT);
        var inLocked = await SeedBookingAsync(lockedSource, otherStudent.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));

        using var client1 = await LoginAsync(factory, student);
        var cutoffResp = await SwitchAsync(client1, atCutoff.Id, target.Id);
        using var client2 = await LoginAsync(factory, otherStudent);
        var lockedResp = await SwitchAsync(client2, inLocked.Id, target.Id);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, cutoffResp.StatusCode);
        await AssertErrorEnvelopeAsync(cutoffResp, ErrorCodes.CancellationWindowClosed);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, lockedResp.StatusCode);
        await AssertErrorEnvelopeAsync(lockedResp, ErrorCodes.CancellationWindowClosed);
    }

    [Fact]
    public async Task SwitchTrip_TargetLockedOrAtTMinus12HoursOrBeyond30Days_Returns422BookingWindowClosed()
    {
        var (admin, source, _) = await SeedTripsAsync();
        var lockedTarget = await SeedTripAsync(admin.Id, ServiceDate, Now.AddDays(4), TripStatus.LOCKED);
        var cutoffTarget = await SeedTripAsync(admin.Id, ServiceDate, Now.AddHours(12));
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        foreach (var target in new[] { lockedTarget, cutoffTarget })
        {
            var response = await SwitchAsync(client, booking.Id, target.Id);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            await AssertErrorEnvelopeAsync(response, ErrorCodes.BookingWindowClosed);
        }

        // 45 ngày sau: cả 2 chuyến cùng slot nhưng vượt phạm vi đặt trước 30 ngày (BR-06).
        var farDate = new DateOnly(2028, 4, 15);
        var farDeparture = new DateTimeOffset(2028, 4, 15, 6, 30, 0, VietnamOffset);
        var farSource = await SeedTripAsync(admin.Id, farDate, farDeparture);
        var farTarget = await SeedTripAsync(admin.Id, farDate, farDeparture.AddHours(1));
        var farBooking = await SeedBookingAsync(farSource, student.Id, BookingStatus.CONFIRMED);

        var far = await SwitchAsync(client, farBooking.Id, farTarget.Id);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, far.StatusCode);
        await AssertErrorEnvelopeAsync(far, ErrorCodes.BookingWindowClosed);
    }

    [Fact]
    public async Task SwitchTrip_TargetFull_Returns409TargetTripFull_AndKeepsOriginalTicket()
    {
        var (_, source, target) = await SeedTripsAsync(sourceSeats: 0, targetSeats: 0);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        var waiter = await SeedUserAsync(UserRole.STUDENT);
        var waiting = await SeedBookingAsync(source, waiter.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.TargetTripFull);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == booking.Id)).Status);
        Assert.Equal(BookingStatus.WAITLISTED, (await db.Bookings.SingleAsync(b => b.Id == waiting.Id)).Status);
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == source.Id)).AvailableSeats);
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == target.Id)).AvailableSeats);
        Assert.False(await db.Bookings.AnyAsync(b => b.TripId == target.Id));
    }

    [Fact]
    public async Task SwitchTrip_ConfirmedWithEmptyWaitlist_MovesSeatAndCreatesConfirmedTicket()
    {
        var (_, source, target) = await SeedTripsAsync(sourceSeats: 1, targetSeats: 2);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<SwitchTripResponse>>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.Equal(booking.Id, envelope.Data.CancelledBookingId);
        Assert.Equal(target.Id, envelope.Data.NewBooking.TripId);
        Assert.Equal(BookingStatus.CONFIRMED, envelope.Data.NewBooking.Status);

        await using var db = _postgres.CreateDbContext();
        var old = await db.Bookings.SingleAsync(b => b.Id == booking.Id);
        Assert.Equal(BookingStatus.CANCELLED, old.Status);
        Assert.Equal(Now.ToUniversalTime(), old.CancelledAt);
        var created = await db.Bookings.SingleAsync(b => b.Id == envelope.Data.NewBooking.BookingId);
        Assert.Equal((BookingStatus.CONFIRMED, student.Id, target.Id), (created.Status, created.StudentId, created.TripId));
        Assert.Equal(2, (await db.Trips.SingleAsync(t => t.Id == source.Id)).AvailableSeats);
        Assert.Equal(1, (await db.Trips.SingleAsync(t => t.Id == target.Id)).AvailableSeats);
    }

    [Fact]
    public async Task SwitchTrip_ConfirmedWithWaitlistOnSource_PromotesFirstWaiterAndNotifies()
    {
        var (_, source, target) = await SeedTripsAsync(sourceSeats: 0, targetSeats: 1);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.CONFIRMED);
        var first = await SeedUserAsync(UserRole.STUDENT);
        var second = await SeedUserAsync(UserRole.STUDENT);
        var firstBooking = await SeedBookingAsync(source, first.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        var secondBooking = await SeedBookingAsync(source, second.Id, BookingStatus.WAITLISTED, queueSeq: 2);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == firstBooking.Id)).Status);
        Assert.Equal(BookingStatus.WAITLISTED, (await db.Bookings.SingleAsync(b => b.Id == secondBooking.Id)).Status);
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == source.Id)).AvailableSeats);
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == target.Id)).AvailableSeats);
        var notification = await db.Notifications.SingleAsync(n => n.UserId == first.Id);
        Assert.Equal(NotificationType.WAITLIST_PROMOTED, notification.Type);
        Assert.Equal(source.Id, notification.RelatedTripId);
    }

    [Fact]
    public async Task SwitchTrip_WaitlistedTicket_DoesNotTouchSourceSeats()
    {
        var (_, source, target) = await SeedTripsAsync(sourceSeats: 0, targetSeats: 1);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var booking = await SeedBookingAsync(source, student.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, student);

        var response = await SwitchAsync(client, booking.Id, target.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.CANCELLED, (await db.Bookings.SingleAsync(b => b.Id == booking.Id)).Status);
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == source.Id)).AvailableSeats);
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == target.Id)).AvailableSeats);
    }

    [Fact]
    public async Task SwitchTrip_TwoStudentsRaceForLastTargetSeat_ExactlyOneSucceeds()
    {
        var (_, source, target) = await SeedTripsAsync(sourceSeats: 0, targetSeats: 1);
        var s1 = await SeedUserAsync(UserRole.STUDENT);
        var s2 = await SeedUserAsync(UserRole.STUDENT);
        var b1 = await SeedBookingAsync(source, s1.Id, BookingStatus.CONFIRMED);
        var b2 = await SeedBookingAsync(source, s2.Id, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var c1 = await LoginAsync(factory, s1);
        using var c2 = await LoginAsync(factory, s2);

        var responses = await Task.WhenAll(SwitchAsync(c1, b1.Id, target.Id), SwitchAsync(c2, b2.Id, target.Id));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await AssertErrorEnvelopeAsync(loser, ErrorCodes.TargetTripFull);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(0, (await db.Trips.SingleAsync(t => t.Id == target.Id)).AvailableSeats);
        Assert.Equal(1, (await db.Trips.SingleAsync(t => t.Id == source.Id)).AvailableSeats);
        Assert.Equal(1, await db.Bookings.CountAsync(b => b.TripId == target.Id && b.Status == BookingStatus.CONFIRMED));
        Assert.Equal(1, await db.Bookings.CountAsync(b => b.TripId == source.Id && b.Status == BookingStatus.CONFIRMED));
    }

    private static Task<HttpResponseMessage> SwitchAsync(HttpClient client, Guid bookingId, Guid targetTripId) =>
        client.PostAsJsonAsync($"/api/v1/bookings/{bookingId}/switch-trip", new SwitchTripRequest(targetTripId));

    private static async Task<HttpClient> LoginAsync(BookingsWebApplicationFactory factory, User user)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(user.Email));
        response.EnsureSuccessStatusCode();
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", envelope!.Data.AccessToken);
        return client;
    }

    private static async Task AssertErrorEnvelopeAsync(HttpResponseMessage response, string expectedCode)
    {
        var envelope = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.False(envelope.Success);
        Assert.Equal(expectedCode, envelope.Error.Code);
        Assert.False(string.IsNullOrWhiteSpace(envelope.Error.Message));
    }

    /// <summary>Hai chuyến cùng (ngày, slot, chiều) để đổi qua lại.</summary>
    private async Task<(User Admin, Trip Source, Trip Target)> SeedTripsAsync(
        int sourceSeats = 10,
        int targetSeats = 10,
        DateTimeOffset? sourceDeparture = null)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var source = await SeedTripAsync(admin.Id, ServiceDate, sourceDeparture ?? Now.AddDays(4), availableSeats: sourceSeats);
        var target = await SeedTripAsync(admin.Id, ServiceDate, Now.AddDays(4).AddHours(1), availableSeats: targetSeats);
        return (admin, source, target);
    }

    private async Task<User> SeedUserAsync(UserRole role, DateTimeOffset? bookingBannedUntil = null)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Switch Test {role}",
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
        string slotKey = "SLOT_1_MORNING",
        TripDirection direction = TripDirection.TO_CAMPUS)
    {
        await using var db = _postgres.CreateDbContext();
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = serviceDate,
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.VinhomesId : StopConfiguration.FptuHcmId,
            DestinationStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.FptuHcmId : StopConfiguration.VinhomesId,
            DepartureTime = departureTime.ToUniversalTime(),
            Capacity = capacity,
            AvailableSeats = availableSeats,
            NextQueueSeq = 10,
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
}

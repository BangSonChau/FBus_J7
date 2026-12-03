using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Features.Bookings;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Coordinator;

[Collection(PostgresCollection.Name)]
public sealed class CompleteTripIntegrationTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly DateTimeOffset BaseNow = new(2031, 1, 15, 7, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task CompleteTrip_WithoutTokenOrInvalidToken_Returns401Unauthorized()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var noToken = await client.PostAsync($"/api/v1/coordinator/trips/{Guid.NewGuid()}/complete", null);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        await AssertErrorEnvelopeAsync(noToken, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        var badToken = await client.PostAsync($"/api/v1/coordinator/trips/{Guid.NewGuid()}/complete", null);
        Assert.Equal(HttpStatusCode.Unauthorized, badToken.StatusCode);
        await AssertErrorEnvelopeAsync(badToken, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.ADMIN)]
    public async Task CompleteTrip_NonCoordinatorRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var resp = await client.PostAsync($"/api/v1/coordinator/trips/{Guid.NewGuid()}/complete", null);

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CompleteTrip_NotFound_Returns404ResourceNotFound()
    {
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, coordinator.Email));

        var resp = await client.PostAsync($"/api/v1/coordinator/trips/{Guid.NewGuid()}/complete", null);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.ResourceNotFound);
    }

    [Theory]
    [InlineData(TripStatus.OPEN)]
    [InlineData(TripStatus.LOCKED)]
    [InlineData(TripStatus.COMPLETED)]
    [InlineData(TripStatus.CANCELLED)]
    public async Task CompleteTrip_WhenNotBoarding_Returns409InvalidStateTransition(TripStatus status)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var trip = await SeedTripAsync(admin.Id, status: status);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, coordinator.Email));

        var resp = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task CompleteTrip_TransitionsConfirmedToNoShow_RecordsViolationsAndExcludesBoarded()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var boardedStudent = await SeedUserAsync(UserRole.STUDENT);
        var preNoShowStudent = await SeedUserAsync(UserRole.STUDENT);
        var remainingConfirmedStudent = await SeedUserAsync(UserRole.STUDENT);

        var trip = await SeedTripAsync(admin.Id, status: TripStatus.BOARDING, capacity: 45);
        var bBoarded = await SeedBookingAsync(trip, boardedStudent.Id, BookingStatus.BOARDED);
        var bPreNoShow = await SeedBookingAsync(trip, preNoShowStudent.Id, BookingStatus.NO_SHOW);
        var bConfirmed = await SeedBookingAsync(trip, remainingConfirmedStudent.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, coordinator.Email));

        var resp = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var env = await resp.Content.ReadFromJsonAsync<ApiResponse<CompleteTripResponse>>(JsonOptions);
        Assert.NotNull(env);
        Assert.Equal(trip.Id, env.Data.TripId);
        Assert.Equal(TripStatus.COMPLETED, env.Data.Status);
        Assert.Equal(1, env.Data.BoardedCount);
        Assert.Equal(2, env.Data.NoShowCount);
        Assert.Equal(45, env.Data.Capacity);

        await using var db = _postgres.CreateDbContext();
        Assert.Equal(TripStatus.COMPLETED, (await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id)).Status);
        Assert.Equal(BookingStatus.BOARDED, (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bBoarded.Id)).Status);
        Assert.Equal(BookingStatus.NO_SHOW, (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bPreNoShow.Id)).Status);
        Assert.Equal(BookingStatus.NO_SHOW, (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bConfirmed.Id)).Status);

        var violations = await db.NoShowViolations.AsNoTracking().Where(v => v.TripId == trip.Id).ToListAsync();
        Assert.Equal(2, violations.Count);
        Assert.All(violations, v => Assert.Equal(BaseNow, v.OccurredAt));
        Assert.DoesNotContain(violations, v => v.StudentId == boardedStudent.Id);

        // Calling complete a second time is rejected with 409 and creates no extra violations.
        var secondResp = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);
        Assert.Equal(HttpStatusCode.Conflict, secondResp.StatusCode);
        Assert.Equal(2, await db.NoShowViolations.CountAsync(v => v.TripId == trip.Id));
    }

    [Fact]
    public async Task CompleteTrip_FirstSecondWarning_ThirdBans7DaysAndBlocksNewBooking_BR21_BR22()
    {
        var t1 = BaseNow;
        var fakeTime = new FakeTimeProvider(t1);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var student = await SeedUserAsync(UserRole.STUDENT);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var coordClient = factory.CreateClient();
        coordClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(coordClient, coordinator.Email));

        // 1st and 2nd violation -> NO_SHOW_WARNING, not banned
        foreach (var expectedCount in new[] { 1, 2 })
        {
            var trip = await SeedTripAsync(admin.Id, status: TripStatus.BOARDING);
            var booking = await SeedBookingAsync(trip, student.Id, BookingStatus.CONFIRMED);

            var resp = await coordClient.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

            await using var db = _postgres.CreateDbContext();
            var dbUser = await db.Users.AsNoTracking().SingleAsync(u => u.Id == student.Id);
            Assert.Null(dbUser.BookingBannedUntil);

            var notif = await db.Notifications.AsNoTracking()
                .SingleAsync(n => n.UserId == student.Id && n.RelatedBookingId == booking.Id);
            Assert.Equal(NotificationType.NO_SHOW_WARNING, notif.Type);
            Assert.Contains(expectedCount.ToString(), notif.Title);
            Assert.True(notif.Title.Length <= 150);
            Assert.True(notif.Message.Length <= 500);
        }

        // 3rd violation -> banned for 7 days + BOOKING_RESTRICTED
        var trip3 = await SeedTripAsync(admin.Id, status: TripStatus.BOARDING);
        var booking3 = await SeedBookingAsync(trip3, student.Id, BookingStatus.CONFIRMED);

        var resp3 = await coordClient.PostAsync($"/api/v1/coordinator/trips/{trip3.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, resp3.StatusCode);

        await using (var db = _postgres.CreateDbContext())
        {
            var dbUser = await db.Users.AsNoTracking().SingleAsync(u => u.Id == student.Id);
            Assert.Equal(t1.AddDays(7), dbUser.BookingBannedUntil);

            var notif3 = await db.Notifications.AsNoTracking()
                .SingleAsync(n => n.UserId == student.Id && n.RelatedBookingId == booking3.Id);
            Assert.Equal(NotificationType.BOOKING_RESTRICTED, notif3.Type);
            Assert.True(notif3.Title.Length <= 150);
            Assert.True(notif3.Message.Length <= 500);
        }

        // Banned student tries to book a future OPEN trip -> 403 BOOKING_BANNED
        var futureTrip = await SeedTripAsync(admin.Id, status: TripStatus.OPEN, departureTime: t1.AddDays(3));
        using var studentClient = factory.CreateClient();
        studentClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(studentClient, student.Email));

        var bookResp = await studentClient.PostAsJsonAsync(
            $"/api/v1/trips/{futureTrip.Id}/bookings",
            new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Forbidden, bookResp.StatusCode);
        await AssertErrorEnvelopeAsync(bookResp, ErrorCodes.BookingBanned);
    }

    [Fact]
    public async Task CompleteTrip_DoesNotShortenLongerExistingBan()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var longerBan = BaseNow.AddDays(20);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var student = await SeedUserAsync(UserRole.STUDENT, bookingBannedUntil: longerBan);

        await SeedPastViolationAsync(admin.Id, student.Id, BaseNow.AddDays(-5));
        await SeedPastViolationAsync(admin.Id, student.Id, BaseNow.AddDays(-2));
        var trip3 = await SeedTripAsync(admin.Id, status: TripStatus.BOARDING);
        await SeedBookingAsync(trip3, student.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, coordinator.Email));

        var resp = await client.PostAsync($"/api/v1/coordinator/trips/{trip3.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        await using var db = _postgres.CreateDbContext();
        var dbUser = await db.Users.AsNoTracking().SingleAsync(u => u.Id == student.Id);
        Assert.Equal(longerBan, dbUser.BookingBannedUntil);
    }

    [Fact]
    public async Task CompleteTrip_30DayWindowBoundary_ExcludesOlderThan30DaysAndIncludesExact30Days()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);

        // Student A: 2 violations older than 30 days (30d + 1s ago) + 1 new -> count = 1 -> WARNING, not banned
        var studentOld = await SeedUserAsync(UserRole.STUDENT);
        await SeedPastViolationAsync(admin.Id, studentOld.Id, BaseNow.AddDays(-30).AddSeconds(-1));
        await SeedPastViolationAsync(admin.Id, studentOld.Id, BaseNow.AddDays(-35));

        // Student B: 2 violations at exact 30-day boundary + 1 new -> count = 3 -> BANNED
        var studentBoundary = await SeedUserAsync(UserRole.STUDENT);
        await SeedPastViolationAsync(admin.Id, studentBoundary.Id, BaseNow.AddDays(-30));
        await SeedPastViolationAsync(admin.Id, studentBoundary.Id, BaseNow.AddDays(-30));

        var trip = await SeedTripAsync(admin.Id, status: TripStatus.BOARDING);
        var bOld = await SeedBookingAsync(trip, studentOld.Id, BookingStatus.CONFIRMED);
        var bBoundary = await SeedBookingAsync(trip, studentBoundary.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, coordinator.Email));

        var resp = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        await using var db = _postgres.CreateDbContext();
        var dbOld = await db.Users.AsNoTracking().SingleAsync(u => u.Id == studentOld.Id);
        Assert.Null(dbOld.BookingBannedUntil);
        var notifOld = await db.Notifications.AsNoTracking().SingleAsync(n => n.RelatedBookingId == bOld.Id);
        Assert.Equal(NotificationType.NO_SHOW_WARNING, notifOld.Type);

        var dbBoundary = await db.Users.AsNoTracking().SingleAsync(u => u.Id == studentBoundary.Id);
        Assert.Equal(BaseNow.AddDays(7), dbBoundary.BookingBannedUntil);
        var notifBoundary = await db.Notifications.AsNoTracking().SingleAsync(n => n.RelatedBookingId == bBoundary.Id);
        Assert.Equal(NotificationType.BOOKING_RESTRICTED, notifBoundary.Type);
    }

    [Fact]
    public async Task CompleteTrip_ConcurrentRequests_OnlyOneSucceedsAndNoDuplicateViolations()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(admin.Id, status: TripStatus.BOARDING);
        await SeedBookingAsync(trip, student.Id, BookingStatus.CONFIRMED);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var c1 = factory.CreateClient();
        using var c2 = factory.CreateClient();
        var token = await DevLoginTokenAsync(c1, coordinator.Email);
        c1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        c2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var t1 = Task.Run(async () =>
        {
            await gate.Task;
            return await c1.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);
        });
        var t2 = Task.Run(async () =>
        {
            await gate.Task;
            return await c2.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/complete", null);
        });

        gate.SetResult();
        var results = await Task.WhenAll(t1, t2);

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        await AssertErrorEnvelopeAsync(conflict, ErrorCodes.InvalidStateTransition);

        await using var db = _postgres.CreateDbContext();
        Assert.Equal(1, await db.NoShowViolations.CountAsync(v => v.TripId == trip.Id));
    }

    private async Task<User> SeedUserAsync(UserRole role, DateTimeOffset? bookingBannedUntil = null)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Complete Test {role}",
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
        TripStatus status = TripStatus.BOARDING,
        int capacity = 45,
        DateTimeOffset? departureTime = null)
    {
        var dep = (departureTime ?? BaseNow.AddMinutes(15)).ToUniversalTime();
        var serviceDate = DateOnly.FromDateTime(dep.ToOffset(TimeSpan.FromHours(7)).DateTime);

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
            DepartureTime = dep,
            Capacity = capacity,
            AvailableSeats = capacity,
            Status = status,
            CreatedBy = createdBy,
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Booking> SeedBookingAsync(Trip trip, Guid studentId, BookingStatus status)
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
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    private async Task SeedPastViolationAsync(Guid adminId, Guid studentId, DateTimeOffset occurredAt)
    {
        var trip = await SeedTripAsync(adminId, status: TripStatus.COMPLETED, departureTime: occurredAt);
        var booking = await SeedBookingAsync(trip, studentId, BookingStatus.NO_SHOW);

        await using var db = _postgres.CreateDbContext();
        db.NoShowViolations.Add(new NoShowViolation
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            BookingId = booking.Id,
            TripId = trip.Id,
            OccurredAt = occurredAt.ToUniversalTime(),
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

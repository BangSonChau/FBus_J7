using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Features.Bookings;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Coordinator;

[Collection(PostgresCollection.Name)]
public sealed class CoordinatorIntegrationTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly DateTimeOffset Now = new(2030, 6, 1, 6, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres = postgres;

    // ---------- 401 / 403 ----------

    [Fact]
    public async Task AllEndpoints_WithoutTokenOrInvalidToken_Return401()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        var t = Guid.NewGuid();
        var b = Guid.NewGuid();

        foreach (var send in new Func<HttpClient, Task<HttpResponseMessage>>[]
                 {
                     c => c.GetAsync($"/api/v1/coordinator/trips/{t}/roster"),
                     c => c.PostAsync($"/api/v1/coordinator/trips/{t}/start-boarding", null),
                     c => Attendance(c, t, b, BookingStatus.BOARDED),
                 })
        {
            var anonymous = await send(client);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            await AssertErrorEnvelopeAsync(anonymous, ErrorCodes.Unauthorized);
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        var bad = await client.GetAsync($"/api/v1/coordinator/trips/{t}/roster");
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        await AssertErrorEnvelopeAsync(bad, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.ADMIN)]
    public async Task AllEndpoints_NonCoordinator_Return403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginAsync(factory, user);
        var t = Guid.NewGuid();

        foreach (var response in new[]
                 {
                     await client.GetAsync($"/api/v1/coordinator/trips/{t}/roster"),
                     await client.PostAsync($"/api/v1/coordinator/trips/{t}/start-boarding", null),
                     await Attendance(client, t, Guid.NewGuid(), BookingStatus.BOARDED),
                 })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
        }
    }

    // ---------- roster ----------

    [Fact]
    public async Task Roster_SplitsConfirmedAndWaitlist_WithCountsAndQueueOrder()
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING, capacity: 4, availableSeats: 0);
        var boarded = await SeedTicketAsync(trip, BookingStatus.BOARDED, boardedAt: Now);
        var noShow = await SeedTicketAsync(trip, BookingStatus.NO_SHOW);
        var confirmed = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        var wait2 = await SeedTicketAsync(trip, BookingStatus.WAITLISTED, queueSeq: 7);
        var wait1 = await SeedTicketAsync(trip, BookingStatus.WAITLISTED, queueSeq: 3);
        await SeedTicketAsync(trip, BookingStatus.CANCELLED);
        await SeedTicketAsync(trip, BookingStatus.EXPIRED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.GetAsync($"/api/v1/coordinator/trips/{trip.Id}/roster");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<RosterResponse>>(JsonOptions))!.Data;
        Assert.Equal(
            (trip.Id, trip.TripCode, TripStatus.BOARDING, 4, 3, 1, 1, 2),
            (data.Trip.Id, data.Trip.TripCode, data.Trip.Status, data.Trip.Capacity,
             data.Trip.ConfirmedCount, data.Trip.BoardedCount, data.Trip.NoShowCount, data.Trip.WaitlistCount));
        Assert.Equal(
            new[] { boarded.Id, noShow.Id, confirmed.Id }.Order(),
            data.ConfirmedList.Select(i => i.BookingId).Order());
        var boardedItem = data.ConfirmedList.Single(i => i.BookingId == boarded.Id);
        Assert.Equal(BookingStatus.BOARDED, boardedItem.Status);
        Assert.Equal(Now, boardedItem.BoardedAt);
        Assert.False(string.IsNullOrWhiteSpace(boardedItem.FullName));
        Assert.False(string.IsNullOrWhiteSpace(boardedItem.StudentCode));

        Assert.Equal(new[] { wait1.Id, wait2.Id }, data.Waitlist.Select(i => i.BookingId));
        Assert.Equal(new[] { 3, 7 }, data.Waitlist.Select(i => i.QueueSeq));
        Assert.Equal(new[] { 1, 2 }, data.Waitlist.Select(i => i.WaitlistPosition));
        Assert.All(data.Waitlist, i => Assert.Equal(BookingStatus.WAITLISTED, i.Status));
        Assert.True(data.Trip.BoardedCount <= data.Trip.ConfirmedCount && data.Trip.ConfirmedCount <= data.Trip.Capacity);
    }

    [Fact]
    public async Task Roster_UnknownTrip_Returns404()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.GetAsync($"/api/v1/coordinator/trips/{Guid.NewGuid()}/roster");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task Roster_DraftTrip_Returns404()
    {
        var trip = await SeedTripAsync(TripStatus.DRAFT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.GetAsync($"/api/v1/coordinator/trips/{trip.Id}/roster");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    // ---------- start-boarding ----------

    [Fact]
    public async Task StartBoarding_LockedTrip_MovesToBoardingAndReturnsCounts()
    {
        var trip = await SeedTripAsync(TripStatus.LOCKED);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/start-boarding", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<RosterTripDto>>(JsonOptions))!.Data;
        Assert.Equal((TripStatus.BOARDING, 2, 0), (data.Status, data.ConfirmedCount, data.BoardedCount));
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(TripStatus.BOARDING, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
    }

    [Theory]
    [InlineData(TripStatus.OPEN)]
    [InlineData(TripStatus.BOARDING)]
    [InlineData(TripStatus.COMPLETED)]
    [InlineData(TripStatus.CANCELLED)]
    public async Task StartBoarding_NotLockedTrip_Returns409InvalidStateTransition(TripStatus status)
    {
        var trip = await SeedTripAsync(status);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/start-boarding", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(status, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
    }

    [Fact]
    public async Task StartBoarding_InactiveVehicle_Returns409_AndStaysLocked()
    {
        var trip = await SeedTripAsync(TripStatus.LOCKED);
        await using (var seedDb = _postgres.CreateDbContext())
        {
            var id = Guid.NewGuid();
            seedDb.Vehicles.Add(new Vehicle
            {
                Id = id,
                Name = "Xe tắt",
                LicensePlate = $"51T-{id.ToString("N")[..8].ToUpperInvariant()}",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.VinhomesId,
                IsActive = false,
            });
            await seedDb.SaveChangesAsync();
            (await seedDb.Trips.SingleAsync(t => t.Id == trip.Id)).VehicleId = id;
            await seedDb.SaveChangesAsync();
        }

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/start-boarding", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(TripStatus.LOCKED, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
    }

    [Fact]
    public async Task StartBoarding_DraftTrip_Returns404_AndStaysDraft()
    {
        var trip = await SeedTripAsync(TripStatus.DRAFT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.PostAsync($"/api/v1/coordinator/trips/{trip.Id}/start-boarding", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(TripStatus.DRAFT, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
    }

    [Fact]
    public async Task StartBoarding_UnknownTrip_Returns404()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.PostAsync($"/api/v1/coordinator/trips/{Guid.NewGuid()}/start-boarding", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    // ---------- attendance ----------

    [Fact]
    public async Task Attendance_MarkBoardedThenNoShowThenUndo_UpdatesTicketAndCounts()
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING, capacity: 3, availableSeats: 0);
        var ticket = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.WAITLISTED, queueSeq: 1);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        var (client, coordinator) = await LoginCoordinatorWithUserAsync(factory);
        using var _ = client;

        var boarded = await ReadAttendanceAsync(await Attendance(client, trip.Id, ticket.Id, BookingStatus.BOARDED));
        Assert.Equal((BookingStatus.BOARDED, Now, coordinator.Id), (boarded.Status, boarded.BoardedAt, boarded.CheckedBy));
        Assert.Equal((1, 2, 0, 3), (boarded.BoardedCount, boarded.ConfirmedCount, boarded.NoShowCount, boarded.Capacity));

        var noShow = await ReadAttendanceAsync(await Attendance(client, trip.Id, ticket.Id, BookingStatus.NO_SHOW));
        Assert.Equal((BookingStatus.NO_SHOW, null, coordinator.Id), (noShow.Status, noShow.BoardedAt, noShow.CheckedBy));
        Assert.Equal((0, 2, 1), (noShow.BoardedCount, noShow.ConfirmedCount, noShow.NoShowCount));

        var undone = await ReadAttendanceAsync(await Attendance(client, trip.Id, ticket.Id, BookingStatus.CONFIRMED));
        Assert.Equal((BookingStatus.CONFIRMED, null, null), (undone.Status, undone.BoardedAt, undone.CheckedBy));
        Assert.Equal((0, 2, 0), (undone.BoardedCount, undone.ConfirmedCount, undone.NoShowCount));

        await using var db = _postgres.CreateDbContext();
        var saved = await db.Bookings.SingleAsync(b => b.Id == ticket.Id);
        Assert.Equal((BookingStatus.CONFIRMED, null, null), (saved.Status, saved.BoardedAt, saved.CheckedBy));
    }

    [Fact]
    public async Task Attendance_SameStatusTwice_IsIdempotent()
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING, capacity: 2, availableSeats: 0);
        var ticket = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        var time = new FakeTimeProvider(Now);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, time);
        using var client = await LoginCoordinatorAsync(factory);

        await Attendance(client, trip.Id, ticket.Id, BookingStatus.BOARDED);
        time.Advance(TimeSpan.FromMinutes(5));
        var again = await ReadAttendanceAsync(await Attendance(client, trip.Id, ticket.Id, BookingStatus.BOARDED));

        Assert.Equal((BookingStatus.BOARDED, Now, 1), (again.Status, again.BoardedAt, again.BoardedCount));
    }

    [Theory]
    [InlineData(TripStatus.LOCKED)]
    [InlineData(TripStatus.OPEN)]
    [InlineData(TripStatus.COMPLETED)]
    [InlineData(TripStatus.CANCELLED)]
    public async Task Attendance_TripNotBoarding_Returns409InvalidStateTransition(TripStatus status)
    {
        var trip = await SeedTripAsync(status);
        var ticket = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await Attendance(client, trip.Id, ticket.Id, BookingStatus.BOARDED);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == ticket.Id)).Status);
    }

    [Theory]
    [InlineData(BookingStatus.WAITLISTED)]
    [InlineData(BookingStatus.CANCELLED)]
    [InlineData(BookingStatus.EXPIRED)]
    public async Task Attendance_TicketNotMarkable_Returns409InvalidStateTransition(BookingStatus status)
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING);
        var ticket = await SeedTicketAsync(trip, status, queueSeq: status == BookingStatus.WAITLISTED ? 1 : null);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await Attendance(client, trip.Id, ticket.Id, BookingStatus.BOARDED);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task Attendance_TicketOfAnotherTripOrUnknown_Returns404()
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING);
        var otherTrip = await SeedTripAsync(TripStatus.BOARDING);
        var foreignTicket = await SeedTicketAsync(otherTrip, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        foreach (var response in new[]
                 {
                     await Attendance(client, trip.Id, foreignTicket.Id, BookingStatus.BOARDED),
                     await Attendance(client, trip.Id, Guid.NewGuid(), BookingStatus.BOARDED),
                     await Attendance(client, Guid.NewGuid(), foreignTicket.Id, BookingStatus.BOARDED),
                 })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
        }

        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == foreignTicket.Id)).Status);
    }

    [Theory]
    [InlineData("{\"status\":\"CANCELLED\"}")]
    [InlineData("{\"status\":\"WAITLISTED\"}")]
    [InlineData("{\"status\":\"WHATEVER\"}")]
    [InlineData("{}")]
    public async Task Attendance_InvalidOrMissingStatus_Returns400ValidationError(string json)
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING);
        var ticket = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var response = await client.PatchAsync(
            $"/api/v1/coordinator/trips/{trip.Id}/bookings/{ticket.Id}/attendance",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
        await using var db = _postgres.CreateDbContext();
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == ticket.Id)).Status);
    }

    [Fact]
    public async Task Attendance_ConcurrentMarksOnSameTrip_KeepCountsConsistent()
    {
        var trip = await SeedTripAsync(TripStatus.BOARDING, capacity: 10, availableSeats: 0);
        var tickets = new List<Booking>();
        for (var i = 0; i < 8; i++)
        {
            tickets.Add(await SeedTicketAsync(trip, BookingStatus.CONFIRMED));
        }

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(Now));
        using var client = await LoginCoordinatorAsync(factory);

        var responses = await Task.WhenAll(tickets.Select((t, i) =>
            Attendance(client, trip.Id, t.Id, i % 2 == 0 ? BookingStatus.BOARDED : BookingStatus.NO_SHOW)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var roster = (await (await client.GetAsync($"/api/v1/coordinator/trips/{trip.Id}/roster"))
            .Content.ReadFromJsonAsync<ApiResponse<RosterResponse>>(JsonOptions))!.Data;
        Assert.Equal((8, 4, 4), (roster.Trip.ConfirmedCount, roster.Trip.BoardedCount, roster.Trip.NoShowCount));
        Assert.True(roster.Trip.BoardedCount <= roster.Trip.ConfirmedCount && roster.Trip.ConfirmedCount <= roster.Trip.Capacity);
    }

    // ---------- helpers ----------

    private static Task<HttpResponseMessage> Attendance(HttpClient client, Guid tripId, Guid bookingId, BookingStatus status) =>
        client.PatchAsJsonAsync(
            $"/api/v1/coordinator/trips/{tripId}/bookings/{bookingId}/attendance",
            new { status = status.ToString() });

    private static async Task<AttendanceResponse> ReadAttendanceAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<AttendanceResponse>>(JsonOptions))!.Data;
    }

    private async Task<HttpClient> LoginCoordinatorAsync(BookingsWebApplicationFactory factory) =>
        (await LoginCoordinatorWithUserAsync(factory)).Client;

    private async Task<(HttpClient Client, User Coordinator)> LoginCoordinatorWithUserAsync(BookingsWebApplicationFactory factory)
    {
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        return (await LoginAsync(factory, coordinator), coordinator);
    }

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

    private async Task<User> SeedUserAsync(UserRole role)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Coord Test {role} {Guid.NewGuid():N}"[..40],
            Role = role,
            StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync(TripStatus status, int capacity = 45, int availableSeats = 45)
    {
        await using var db = _postgres.CreateDbContext();
        var admin = new User
        {
            Id = Guid.NewGuid(),
            Email = $"admin-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = "Coord Test Admin",
            Role = UserRole.ADMIN,
        };
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = new DateOnly(2030, 6, 1),
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.VinhomesId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = Now.AddHours(1),
            Capacity = capacity,
            AvailableSeats = availableSeats,
            NextQueueSeq = 20,
            Status = status,
            CreatedBy = admin.Id,
        };
        db.Users.Add(admin);
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Booking> SeedTicketAsync(
        Trip trip, BookingStatus status, int? queueSeq = null, DateTimeOffset? boardedAt = null)
    {
        var student = await SeedUserAsync(UserRole.STUDENT);
        await using var db = _postgres.CreateDbContext();
        var ticket = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = student.Id,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = status,
            QueueSeq = queueSeq,
            BoardedAt = boardedAt,
        };
        db.Bookings.Add(ticket);
        await db.SaveChangesAsync();
        return ticket;
    }
}

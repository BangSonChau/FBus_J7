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
public sealed class BookingsIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task CreateBooking_WithoutTokenOrMalformedToken_Returns401Unauthorized()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var noToken = await client.PostAsJsonAsync($"/api/v1/trips/{Guid.NewGuid()}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        await AssertErrorEnvelopeAsync(noToken, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        var badToken = await client.PostAsJsonAsync($"/api/v1/trips/{Guid.NewGuid()}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Unauthorized, badToken.StatusCode);
        await AssertErrorEnvelopeAsync(badToken, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task CreateBooking_NonStudentRole_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var response = await client.PostAsJsonAsync($"/api/v1/trips/{Guid.NewGuid()}/bookings", new CreateBookingRequest(false));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CreateBooking_TripNotFound_Returns404ResourceNotFound()
    {
        var now = new DateTimeOffset(2027, 2, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var student = await SeedUserAsync(UserRole.STUDENT);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var response = await client.PostAsJsonAsync($"/api/v1/trips/{Guid.NewGuid()}/bookings", new CreateBookingRequest(false));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task CreateBooking_BannedStudent_Returns403BookingBanned_AndExpiredBanSucceeds()
    {
        var now = new DateTimeOffset(2027, 2, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var bannedStudent = await SeedUserAsync(UserRole.STUDENT, bookingBannedUntil: now.AddMinutes(30).ToUniversalTime());
        var unbannedStudent = await SeedUserAsync(UserRole.STUDENT, bookingBannedUntil: now.ToUniversalTime());
        var trip = await SeedTripAsync(admin.Id, new DateOnly(2027, 2, 5), departureTime: new DateTimeOffset(2027, 2, 5, 6, 30, 0, VietnamOffset));

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var bannedClient = factory.CreateClient();
        bannedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(bannedClient, bannedStudent.Email));

        var bannedResponse = await bannedClient.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Forbidden, bannedResponse.StatusCode);
        await AssertErrorEnvelopeAsync(bannedResponse, ErrorCodes.BookingBanned);

        using var okClient = factory.CreateClient();
        okClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(okClient, unbannedStudent.Email));

        var okResponse = await okClient.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Created, okResponse.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_OnDraftTrip_Returns404ResourceNotFound_AndCreatesNothing()
    {
        var now = new DateTimeOffset(2027, 3, 1, 10, 0, 0, VietnamOffset);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var draftTrip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 3, 10),
            departureTime: new DateTimeOffset(2027, 3, 10, 6, 30, 0, VietnamOffset),
            status: TripStatus.DRAFT);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, new FakeTimeProvider(now));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var resp = await client.PostAsJsonAsync($"/api/v1/trips/{draftTrip.Id}/bookings", new CreateBookingRequest(true));

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        await AssertErrorEnvelopeAsync(resp, ErrorCodes.ResourceNotFound);
        await using var db = _postgres.CreateDbContext();
        Assert.False(await db.Bookings.AnyAsync(b => b.TripId == draftTrip.Id));
    }

    [Fact]
    public async Task CreateBooking_WindowClosed_RejectsNonOpenAndAfterTMinus12HoursAndOver30Days()
    {
        var now = new DateTimeOffset(2027, 3, 1, 10, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);

        var lockedTrip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 3, 5),
            departureTime: new DateTimeOffset(2027, 3, 5, 6, 30, 0, VietnamOffset),
            status: TripStatus.LOCKED);

        var exactLockBoundaryTrip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 3, 1),
            departureTime: now.AddHours(12));

        var over30DaysTrip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 4, 1), // 2027-03-01 + 31 days
            departureTime: new DateTimeOffset(2027, 4, 1, 6, 30, 0, VietnamOffset));

        var within30DaysTrip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 3, 31), // 2027-03-01 + 30 days (allowed)
            departureTime: new DateTimeOffset(2027, 3, 31, 6, 30, 0, VietnamOffset));

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        foreach (var badTrip in new[] { lockedTrip, exactLockBoundaryTrip, over30DaysTrip })
        {
            var resp = await client.PostAsJsonAsync($"/api/v1/trips/{badTrip.Id}/bookings", new CreateBookingRequest(true));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
            await AssertErrorEnvelopeAsync(resp, ErrorCodes.BookingWindowClosed);
        }

        var okResp = await client.PostAsJsonAsync($"/api/v1/trips/{within30DaysTrip.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Created, okResp.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_SeatsAvailableAndNoWaitlist_ConfirmsAndDecrementsAvailableSeats()
    {
        var now = new DateTimeOffset(2027, 4, 10, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 4, 15),
            departureTime: new DateTimeOffset(2027, 4, 15, 6, 30, 0, VietnamOffset),
            capacity: 5,
            availableSeats: 5);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var response = await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<CreateBookingResponse>>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.True(envelope.Success);
        Assert.Equal(trip.Id, envelope.Data.TripId);
        Assert.Equal(BookingStatus.CONFIRMED, envelope.Data.Status);
        Assert.Null(envelope.Data.WaitlistPosition);

        await using var db = _postgres.CreateDbContext();
        var updatedTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(4, updatedTrip.AvailableSeats);
    }

    [Fact]
    public async Task CreateBooking_WhenWaitlistExistsEvenWithAvailableSeats_DoesNotJumpWaitlist_BR08()
    {
        var now = new DateTimeOffset(2027, 4, 10, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var waitingStudent = await SeedUserAsync(UserRole.STUDENT);
        var newStudent = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 4, 16),
            departureTime: new DateTimeOffset(2027, 4, 16, 6, 30, 0, VietnamOffset),
            capacity: 5,
            availableSeats: 1,
            nextQueueSeq: 2);

        await using (var db = _postgres.CreateDbContext())
        {
            db.Bookings.Add(new Booking
            {
                Id = Guid.NewGuid(),
                TripId = trip.Id,
                StudentId = waitingStudent.Id,
                ServiceDate = trip.ServiceDate,
                SlotKey = trip.SlotKey,
                Direction = trip.Direction,
                Status = BookingStatus.WAITLISTED,
                QueueSeq = 1,
            });
            await db.SaveChangesAsync();
        }

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, newStudent.Email));

        var rejectResp = await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Conflict, rejectResp.StatusCode);
        await AssertErrorEnvelopeAsync(rejectResp, ErrorCodes.TripFull);

        var waitlistResp = await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(true));
        Assert.Equal(HttpStatusCode.Created, waitlistResp.StatusCode);
        var envelope = await waitlistResp.Content.ReadFromJsonAsync<ApiResponse<CreateBookingResponse>>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.Equal(BookingStatus.WAITLISTED, envelope.Data.Status);
        Assert.Equal(2, envelope.Data.WaitlistPosition);
    }

    [Fact]
    public async Task CreateBooking_FullTrip_ReturnsTripFullOrEntersWaitlist()
    {
        var now = new DateTimeOffset(2027, 4, 10, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student1 = await SeedUserAsync(UserRole.STUDENT);
        var student2 = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 4, 17),
            departureTime: new DateTimeOffset(2027, 4, 17, 6, 30, 0, VietnamOffset),
            capacity: 1,
            availableSeats: 0);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);

        using var client1 = factory.CreateClient();
        client1.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client1, student1.Email));

        var tripFullResp = await client1.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Conflict, tripFullResp.StatusCode);
        await AssertErrorEnvelopeAsync(tripFullResp, ErrorCodes.TripFull);

        var w1Resp = await client1.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(true));
        Assert.Equal(HttpStatusCode.Created, w1Resp.StatusCode);
        var w1 = (await w1Resp.Content.ReadFromJsonAsync<ApiResponse<CreateBookingResponse>>(JsonOptions))!.Data;
        Assert.Equal(BookingStatus.WAITLISTED, w1.Status);
        Assert.Equal(1, w1.WaitlistPosition);

        using var client2 = factory.CreateClient();
        client2.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client2, student2.Email));

        var w2Resp = await client2.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(true));
        Assert.Equal(HttpStatusCode.Created, w2Resp.StatusCode);
        var w2 = (await w2Resp.Content.ReadFromJsonAsync<ApiResponse<CreateBookingResponse>>(JsonOptions))!.Data;
        Assert.Equal(BookingStatus.WAITLISTED, w2.Status);
        Assert.Equal(2, w2.WaitlistPosition);
    }

    [Fact]
    public async Task CreateBooking_SameSlotAndDirection_Returns409SlotConflict_WhileOppositeDirectionAndOtherSlotSucceed()
    {
        var now = new DateTimeOffset(2027, 4, 10, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var date = new DateOnly(2027, 4, 18);

        var tripA = await SeedTripAsync(admin.Id, date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS, departureTime: new DateTimeOffset(2027, 4, 18, 6, 30, 0, VietnamOffset));
        var tripB = await SeedTripAsync(admin.Id, date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS, departureTime: new DateTimeOffset(2027, 4, 18, 6, 35, 0, VietnamOffset));
        var tripOpposite = await SeedTripAsync(admin.Id, date, slotKey: "SLOT_1_MORNING", direction: TripDirection.FROM_CAMPUS, departureTime: new DateTimeOffset(2027, 4, 18, 11, 30, 0, VietnamOffset));
        var tripOtherSlot = await SeedTripAsync(admin.Id, date, slotKey: "SLOT_3_AFTERNOON", direction: TripDirection.TO_CAMPUS, departureTime: new DateTimeOffset(2027, 4, 18, 12, 30, 0, VietnamOffset));

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var first = await client.PostAsJsonAsync($"/api/v1/trips/{tripA.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var conflict = await client.PostAsJsonAsync($"/api/v1/trips/{tripB.Id}/bookings", new CreateBookingRequest(true));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        await AssertErrorEnvelopeAsync(conflict, ErrorCodes.SlotConflict);

        var opposite = await client.PostAsJsonAsync($"/api/v1/trips/{tripOpposite.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Created, opposite.StatusCode);

        var otherSlot = await client.PostAsJsonAsync($"/api/v1/trips/{tripOtherSlot.Id}/bookings", new CreateBookingRequest(false));
        Assert.Equal(HttpStatusCode.Created, otherSlot.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_LastSeatConcurrentWithWaitlist_OnlyOneConfirmedAndUniqueWaitlistOrder()
    {
        const int concurrentUsers = 10;
        var now = new DateTimeOffset(2027, 5, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var trip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 5, 5),
            departureTime: new DateTimeOffset(2027, 5, 5, 6, 30, 0, VietnamOffset),
            capacity: 1,
            availableSeats: 1);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);

        var clients = new List<HttpClient>(concurrentUsers);
        for (var i = 0; i < concurrentUsers; i++)
        {
            var student = await SeedUserAsync(UserRole.STUDENT);
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));
            clients.Add(client);
        }

        try
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = clients.Select(async c =>
            {
                await gate.Task;
                return await c.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(true));
            }).ToArray();

            gate.SetResult();
            var responses = await Task.WhenAll(tasks);

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

            var results = new List<CreateBookingResponse>(concurrentUsers);
            foreach (var r in responses)
            {
                var env = await r.Content.ReadFromJsonAsync<ApiResponse<CreateBookingResponse>>(JsonOptions);
                Assert.NotNull(env);
                results.Add(env.Data);
            }

            Assert.Single(results, r => r.Status == BookingStatus.CONFIRMED);
            var waitlisted = results.Where(r => r.Status == BookingStatus.WAITLISTED).ToList();
            Assert.Equal(concurrentUsers - 1, waitlisted.Count);
            Assert.Equal(Enumerable.Range(1, concurrentUsers - 1), waitlisted.Select(w => w.WaitlistPosition!.Value).OrderBy(p => p));

            await using var db = _postgres.CreateDbContext();
            var dbTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
            Assert.Equal(0, dbTrip.AvailableSeats);
        }
        finally
        {
            foreach (var c in clients)
            {
                c.Dispose();
            }
        }
    }

    [Fact]
    public async Task CreateBooking_LastSeatConcurrentWithoutWaitlist_OnlyOneConfirmedAndRestTripFull()
    {
        const int concurrentUsers = 8;
        var now = new DateTimeOffset(2027, 5, 1, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var trip = await SeedTripAsync(
            admin.Id,
            new DateOnly(2027, 5, 6),
            departureTime: new DateTimeOffset(2027, 5, 6, 6, 30, 0, VietnamOffset),
            capacity: 1,
            availableSeats: 1);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);

        var clients = new List<HttpClient>(concurrentUsers);
        for (var i = 0; i < concurrentUsers; i++)
        {
            var student = await SeedUserAsync(UserRole.STUDENT);
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));
            clients.Add(client);
        }

        try
        {
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = clients.Select(async c =>
            {
                await gate.Task;
                return await c.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false));
            }).ToArray();

            gate.SetResult();
            var responses = await Task.WhenAll(tasks);

            var created = responses.Where(r => r.StatusCode == HttpStatusCode.Created).ToList();
            var conflicts = responses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();

            Assert.Single(created);
            Assert.Equal(concurrentUsers - 1, conflicts.Count);

            foreach (var conflictResp in conflicts)
            {
                await AssertErrorEnvelopeAsync(conflictResp, ErrorCodes.TripFull);
            }

            await using var db = _postgres.CreateDbContext();
            var dbTrip = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
            Assert.Equal(0, dbTrip.AvailableSeats);
        }
        finally
        {
            foreach (var c in clients)
            {
                c.Dispose();
            }
        }
    }

    private async Task<User> SeedUserAsync(UserRole role, DateTimeOffset? bookingBannedUntil = null)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Bookings Test {role}",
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
        string slotKey = "SLOT_1_MORNING",
        TripDirection direction = TripDirection.TO_CAMPUS,
        DateTimeOffset? departureTime = null,
        int capacity = 45,
        int availableSeats = 45,
        int nextQueueSeq = 1,
        TripStatus status = TripStatus.OPEN)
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
            DepartureTime = (departureTime ?? new DateTimeOffset(serviceDate.ToDateTime(new TimeOnly(6, 30)), VietnamOffset)).ToUniversalTime(),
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

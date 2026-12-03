using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Features.Bookings;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Trips;

[Collection(PostgresCollection.Name)]
public sealed class TripDraftLifecycleIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly DateTimeOffset BaseNow = new(2031, 4, 1, 8, 0, 0, VietnamOffset);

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
        var tripIds = await db.Trips
            .Where(t => t.VehicleId.HasValue && _createdVehicleIds.Contains(t.VehicleId.Value))
            .Select(t => t.Id)
            .ToListAsync();

        if (tripIds.Count > 0)
        {
            await db.Notifications.Where(n => n.RelatedTripId.HasValue && tripIds.Contains(n.RelatedTripId.Value)).ExecuteDeleteAsync();
            await db.Bookings.Where(b => tripIds.Contains(b.TripId)).ExecuteDeleteAsync();
            await db.Trips.Where(t => tripIds.Contains(t.Id)).ExecuteDeleteAsync();
        }

        if (_createdVehicleIds.Count > 0)
        {
            await db.Vehicles.Where(v => _createdVehicleIds.Contains(v.Id)).ExecuteDeleteAsync();
        }

        if (_createdStopIds.Count > 0)
        {
            await db.Stops.Where(s => _createdStopIds.Contains(s.Id)).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task CreateTrip_VehicleValidation_RejectsInvalidAndReturns404ForUnknownVehicle()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var inactiveVehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId, capacity: 45, isActive: false);
        var wrongStopVehicle = await SeedVehicleAsync(StopConfiguration.VinhomesId, capacity: 45, isActive: true);
        var smallVehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId, capacity: 20, isActive: true);

        var fakeTime = new FakeTimeProvider(BaseNow);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var dep = new DateTimeOffset(2031, 4, 5, 6, 0, 0, VietnamOffset);

        // Unknown vehicle -> 404
        var unknownRes = await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(dep, Guid.NewGuid()), JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, unknownRes.StatusCode);
        await AssertErrorEnvelopeAsync(unknownRes, ErrorCodes.ResourceNotFound);

        // Inactive vehicle, wrong stop vehicle, capacity > vehicle.capacity -> 400
        foreach (var req in new[]
                 {
                     BuildRequest(dep, inactiveVehicle.Id),
                     BuildRequest(dep, wrongStopVehicle.Id),
                     BuildRequest(dep, smallVehicle.Id, capacity: 21),
                 })
        {
            var res = await client.PostAsJsonAsync("/api/v1/admin/trips", req, JsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            await AssertErrorEnvelopeAsync(res, ErrorCodes.ValidationError);
        }

        // Omitted capacity defaults to vehicle.Capacity
        var defaultCapRes = await client.PostAsJsonAsync(
            "/api/v1/admin/trips",
            BuildRequest(dep, smallVehicle.Id, capacity: null),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, defaultCapRes.StatusCode);
        var created = (await defaultCapRes.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        Assert.Equal(20, created.Capacity);
        Assert.Equal(TripStatus.DRAFT, created.Status);
        Assert.NotNull(created.Vehicle);
        Assert.Equal(smallVehicle.Id, created.Vehicle.Id);
    }

    [Fact]
    public async Task CreateTrip_PublishNowBehavior_DraftAllowsWithin12h_PublishNowTrueRejectsWithin12h()
    {
        var now = new DateTimeOffset(2031, 4, 5, 1, 0, 0, VietnamOffset); // 5h before 06:00
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var vehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var dep = new DateTimeOffset(2031, 4, 5, 6, 0, 0, VietnamOffset);

        var publishFail = await client.PostAsJsonAsync(
            "/api/v1/admin/trips",
            BuildRequest(dep, vehicle.Id, publishNow: true),
            JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, publishFail.StatusCode);
        await AssertErrorEnvelopeAsync(publishFail, ErrorCodes.BookingWindowClosed);

        var draftOk = await client.PostAsJsonAsync(
            "/api/v1/admin/trips",
            BuildRequest(dep, vehicle.Id, publishNow: false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, draftOk.StatusCode);
        var trip = (await draftOk.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        Assert.Equal(TripStatus.DRAFT, trip.Status);
    }

    [Fact]
    public async Task CreateTrip_DuplicateVehicleSameSlotDirection_Returns409VehicleConflict_AndCancelledAllowsReuse()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var backupVehicle = await SeedVehicleAsync(null);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var dep = new DateTimeOffset(2031, 4, 6, 6, 0, 0, VietnamOffset);

        var firstRes = await client.PostAsJsonAsync(
            "/api/v1/admin/trips",
            BuildRequest(dep, backupVehicle.Id, publishNow: true),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, firstRes.StatusCode);
        var firstTrip = (await firstRes.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        var conflictRes = await client.PostAsJsonAsync(
            "/api/v1/admin/trips",
            BuildRequest(dep, backupVehicle.Id, publishNow: false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, conflictRes.StatusCode);
        await AssertErrorEnvelopeAsync(conflictRes, ErrorCodes.VehicleConflict);

        // Cancel first trip -> vehicle can be reused in same slot & direction.
        var cancelRes = await client.PostAsJsonAsync(
            $"/api/v1/admin/trips/{firstTrip.Id}/cancel",
            new CancelTripRequest { Reason = "Đổi lịch" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);

        var reuseRes = await client.PostAsJsonAsync(
            "/api/v1/admin/trips",
            BuildRequest(dep, backupVehicle.Id, publishNow: false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, reuseRes.StatusCode);
    }

    [Fact]
    public async Task CreateTrip_ConcurrentSameVehicleSameSlot_OnlyOneCreatedAndOneVehicleConflict()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var vehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var c1 = factory.CreateClient();
        using var c2 = factory.CreateClient();
        var token = await DevLoginTokenAsync(c1, admin.Email);
        c1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        c2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var dep = new DateTimeOffset(2031, 4, 7, 6, 0, 0, VietnamOffset);
        var req = BuildRequest(dep, vehicle.Id, publishNow: false);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var t1 = Task.Run(async () =>
        {
            await gate.Task;
            return await c1.PostAsJsonAsync("/api/v1/admin/trips", req, JsonOptions);
        });
        var t2 = Task.Run(async () =>
        {
            await gate.Task;
            return await c2.PostAsJsonAsync("/api/v1/admin/trips", req, JsonOptions);
        });

        gate.SetResult();
        var results = await Task.WhenAll(t1, t2);

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        await AssertErrorEnvelopeAsync(conflict, ErrorCodes.VehicleConflict);
    }

    [Fact]
    public async Task UpdateAndDeleteDraftTrip_PutAndDeleteWorkOnDraft_AndRejectNonDraftWith409()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var v1 = await SeedVehicleAsync(null, capacity: 40);
        var v2 = await SeedVehicleAsync(null, capacity: 30);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var dep1 = new DateTimeOffset(2031, 4, 8, 6, 0, 0, VietnamOffset);
        var createRes = await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(dep1, v1.Id, capacity: null), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var draft = (await createRes.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        // PUT on DRAFT updating fields + same vehicle (no self-conflict) or switching to v2
        var dep2 = new DateTimeOffset(2031, 4, 9, 6, 15, 0, VietnamOffset);
        var putRes = await client.PutAsJsonAsync(
            $"/api/v1/admin/trips/{draft.Id}",
            BuildRequest(dep2, v2.Id, capacity: 25),
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);
        var updated = (await putRes.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        Assert.Equal(v2.Id, updated.Vehicle!.Id);
        Assert.Equal(25, updated.Capacity);
        Assert.Equal(25, updated.AvailableSeats);

        // DELETE DRAFT frees v2 immediately
        var delRes = await client.DeleteAsync($"/api/v1/admin/trips/{draft.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delRes.StatusCode);

        // Recreate with v2 as OPEN (publishNow = true)
        var openRes = await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(dep2, v2.Id, capacity: null, publishNow: true), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, openRes.StatusCode);
        var openTrip = (await openRes.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        // PUT and DELETE on OPEN -> 409 INVALID_STATE_TRANSITION
        var putOpen = await client.PutAsJsonAsync($"/api/v1/admin/trips/{openTrip.Id}", BuildRequest(dep2, v2.Id, capacity: null), JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, putOpen.StatusCode);
        await AssertErrorEnvelopeAsync(putOpen, ErrorCodes.InvalidStateTransition);

        var delOpen = await client.DeleteAsync($"/api/v1/admin/trips/{openTrip.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delOpen.StatusCode);
        await AssertErrorEnvelopeAsync(delOpen, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task PublishTrip_ValidatesWindowStopAndVehicle_AndTransitionsDraftToOpen()
    {
        var now = new DateTimeOffset(2031, 4, 10, 8, 0, 0, VietnamOffset);
        var fakeTime = new FakeTimeProvider(now);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var vehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var dep = new DateTimeOffset(2031, 4, 11, 6, 0, 0, VietnamOffset);
        var draft = (await (await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(dep, vehicle.Id), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        // Deactivate vehicle -> publish fails with 400
        await using (var db = _postgres.CreateDbContext())
        {
            await db.Vehicles.Where(v => v.Id == vehicle.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, false));
        }

        var inactiveVehRes = await client.PostAsync($"/api/v1/admin/trips/{draft.Id}/publish", null);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveVehRes.StatusCode);
        await AssertErrorEnvelopeAsync(inactiveVehRes, ErrorCodes.ValidationError);

        await using (var db = _postgres.CreateDbContext())
        {
            await db.Vehicles.Where(v => v.Id == vehicle.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, true));
        }

        // Test publish success & 409 on non-draft first, then test 422 on a second draft after advancing time.
        var draft2 = (await (await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(dep.AddDays(1), vehicle.Id), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        var publishOk = await client.PostAsync($"/api/v1/admin/trips/{draft.Id}/publish", null);
        Assert.Equal(HttpStatusCode.OK, publishOk.StatusCode);
        var published = (await publishOk.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        Assert.Equal(TripStatus.OPEN, published.Status);

        var publishAgain = await client.PostAsync($"/api/v1/admin/trips/{draft.Id}/publish", null);
        Assert.Equal(HttpStatusCode.Conflict, publishAgain.StatusCode);
        await AssertErrorEnvelopeAsync(publishAgain, ErrorCodes.InvalidStateTransition);

        // Advance time past draft2's T - 12h -> 422 BOOKING_WINDOW_CLOSED
        fakeTime.SetUtcNow(dep.AddDays(1).AddHours(-12).ToUniversalTime());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var windowRes = await client.PostAsync($"/api/v1/admin/trips/{draft2.Id}/publish", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, windowRes.StatusCode);
        await AssertErrorEnvelopeAsync(windowRes, ErrorCodes.BookingWindowClosed);
    }

    [Fact]
    public async Task PublishDay_AllOrNothing_Returns422Or400WithAllFailures_OrPublishesAll()
    {
        var serviceDate = new DateOnly(2031, 4, 20);
        var depMorning = new DateTimeOffset(serviceDate.ToDateTime(new TimeOnly(6, 0)), VietnamOffset);
        var depEvening = new DateTimeOffset(serviceDate.ToDateTime(new TimeOnly(17, 45)), VietnamOffset);

        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var inactiveStop = await SeedStopAsync();
        var v1 = await SeedVehicleAsync(null);
        var v2 = await SeedVehicleAsync(null);
        var v3 = await SeedVehicleAsync(null);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var d1 = (await (await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(depMorning, v1.Id), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        var d2 = (await (await client.PostAsJsonAsync(
                "/api/v1/admin/trips",
                BuildRequest(depEvening, v2.Id, TripDirection.FROM_CAMPUS, StopConfiguration.FptuHcmId, inactiveStop.Id, "SLOT_4_EVENING"),
                JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        var d3 = (await (await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(depMorning, v3.Id), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        // 1. Deactivate v1 and inactiveStop -> publish-day returns 400 with BOTH failures and changes nothing.
        await using (var db = _postgres.CreateDbContext())
        {
            await db.Vehicles.Where(v => v.Id == v1.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, false));
            await db.Stops.Where(s => s.Id == inactiveStop.Id).ExecuteUpdateAsync(s => s.SetProperty(st => st.IsActive, false));
        }

        var fail400 = await client.PostAsJsonAsync("/api/v1/admin/trips/publish-day", new PublishDayRequest { ServiceDate = serviceDate }, JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, fail400.StatusCode);
        await AssertFailureReasonsAsync(fail400, ErrorCodes.ValidationError, ["VEHICLE_INACTIVE", "STOP_INACTIVE"]);

        await using (var db = _postgres.CreateDbContext())
        {
            Assert.Equal(3, await db.Trips.CountAsync(t => t.ServiceDate == serviceDate && t.Status == TripStatus.DRAFT));
        }

        // 2. Advance past morning T - 12h while stop is still inactive -> 422 with WINDOW_CLOSED + STOP_INACTIVE.
        fakeTime.SetUtcNow(depMorning.AddHours(-11).ToUniversalTime());
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var fail422 = await client.PostAsJsonAsync("/api/v1/admin/trips/publish-day", new PublishDayRequest { ServiceDate = serviceDate }, JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fail422.StatusCode);
        await AssertFailureReasonsAsync(fail422, ErrorCodes.BookingWindowClosed, ["WINDOW_CLOSED", "STOP_INACTIVE"]);

        // 3. Restore all and test publish-day success on a fresh future date.
        var futureDate = new DateOnly(2031, 4, 22);
        var futureMorning = new DateTimeOffset(futureDate.ToDateTime(new TimeOnly(6, 0)), VietnamOffset);
        var futureEvening = new DateTimeOffset(futureDate.ToDateTime(new TimeOnly(17, 45)), VietnamOffset);

        await using (var db = _postgres.CreateDbContext())
        {
            await db.Vehicles.Where(v => v.Id == v1.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.IsActive, true));
            await db.Stops.Where(s => s.Id == inactiveStop.Id).ExecuteUpdateAsync(s => s.SetProperty(st => st.IsActive, true));
        }

        var f1 = (await (await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(futureMorning, v1.Id), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        var f2 = (await (await client.PostAsJsonAsync(
                "/api/v1/admin/trips",
                BuildRequest(futureEvening, v2.Id, TripDirection.FROM_CAMPUS, StopConfiguration.FptuHcmId, inactiveStop.Id, "SLOT_4_EVENING"),
                JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;
        var f3 = (await (await client.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(futureMorning, v3.Id), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        var ok = await client.PostAsJsonAsync("/api/v1/admin/trips/publish-day", new PublishDayRequest { ServiceDate = futureDate }, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var body = (await ok.Content.ReadFromJsonAsync<ApiResponse<PublishDayResponse>>(JsonOptions))!.Data;
        Assert.Equal(3, body.PublishedCount);
        Assert.All(body.Trips, t => Assert.Equal(TripStatus.OPEN, t.Status));
        Assert.Contains(body.Trips, t => t.Id == f1.Id);
        Assert.Contains(body.Trips, t => t.Id == f2.Id);
        Assert.Contains(body.Trips, t => t.Id == f3.Id);
    }

    [Fact]
    public async Task VehicleDto_EmbeddedInSearchMyBookingsAndCoordinatorRoster()
    {
        var fakeTime = new FakeTimeProvider(BaseNow);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var vehicle = await SeedVehicleAsync(StopConfiguration.KtxDhqgId, capacity: 35);

        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString, fakeTime);
        using var adminClient = factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(adminClient, admin.Email));

        var dep = new DateTimeOffset(2031, 4, 25, 6, 0, 0, VietnamOffset);
        var trip = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/trips", BuildRequest(dep, vehicle.Id, capacity: null, publishNow: true), JsonOptions))
            .Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(JsonOptions))!.Data;

        using var studentClient = factory.CreateClient();
        studentClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(studentClient, student.Email));

        var search = (await (await studentClient.GetAsync($"/api/v1/trips?date={trip.ServiceDate:yyyy-MM-dd}"))
            .Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions))!.Data;
        var foundTrip = Assert.Single(search, t => t.Id == trip.Id);
        Assert.NotNull(foundTrip.Vehicle);
        Assert.Equal(vehicle.LicensePlate, foundTrip.Vehicle.LicensePlate);

        var bookRes = await studentClient.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, bookRes.StatusCode);

        var myBookings = (await (await studentClient.GetAsync("/api/v1/bookings/my"))
            .Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<MyBookingResponse>>>(JsonOptions))!.Data;
        var myBooking = Assert.Single(myBookings, b => b.Trip.Id == trip.Id);
        Assert.NotNull(myBooking.Trip.Vehicle);
        Assert.Equal(vehicle.LicensePlate, myBooking.Trip.Vehicle.LicensePlate);

        using var coordClient = factory.CreateClient();
        coordClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(coordClient, coordinator.Email));

        var roster = (await (await coordClient.GetAsync($"/api/v1/coordinator/trips/{trip.Id}/roster"))
            .Content.ReadFromJsonAsync<ApiResponse<RosterResponse>>(JsonOptions))!.Data;
        Assert.NotNull(roster.Trip.Vehicle);
        Assert.Equal(vehicle.LicensePlate, roster.Trip.Vehicle.LicensePlate);
    }

    private static CreateTripRequest BuildRequest(
        DateTimeOffset departureTime,
        Guid vehicleId,
        TripDirection direction = TripDirection.TO_CAMPUS,
        Guid? originStopId = null,
        Guid? destinationStopId = null,
        string slotKey = "SLOT_1_MORNING",
        int? capacity = 45,
        bool publishNow = false) =>
        new()
        {
            ServiceDate = DateOnly.FromDateTime(departureTime.ToOffset(VietnamOffset).DateTime),
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = originStopId ?? (direction == TripDirection.TO_CAMPUS ? StopConfiguration.KtxDhqgId : StopConfiguration.FptuHcmId),
            DestinationStopId = destinationStopId ?? (direction == TripDirection.TO_CAMPUS ? StopConfiguration.FptuHcmId : StopConfiguration.KtxDhqgId),
            DepartureTime = departureTime,
            VehicleId = vehicleId,
            Capacity = capacity,
            PublishNow = publishNow,
        };

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"draft.trips.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Vehicle> SeedVehicleAsync(Guid? assignedStopId, int capacity = 45, bool isActive = true)
    {
        var vehicle = new Vehicle
        {
            Id = Guid.NewGuid(),
            Name = $"Draft Bus {Guid.NewGuid():N}"[..18],
            LicensePlate = $"51F-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}",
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

    private async Task<Stop> SeedStopAsync()
    {
        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"ST_{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            Name = "Trạm test",
            IsCampus = false,
            IsActive = true,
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

    private static async Task AssertFailureReasonsAsync(
        HttpResponseMessage response,
        string expectedCode,
        string[] expectedReasons)
    {
        var raw = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(raw);
        var error = doc.RootElement.GetProperty("error");
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        var failures = error.GetProperty("details").GetProperty("failures").EnumerateArray().ToList();
        var reasons = failures.Select(f => f.GetProperty("reason").GetString()).ToList();
        foreach (var expected in expectedReasons)
        {
            Assert.Contains(expected, reasons);
        }
    }
}

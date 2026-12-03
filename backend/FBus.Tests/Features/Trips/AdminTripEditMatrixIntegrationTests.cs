using System.Net;
using System.Net.Http.Json;
using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FBus.Tests.Features.Trips.TripTestSupport;

namespace FBus.Tests.Features.Trips;

/// <summary>BR-18: ma trận sửa chuyến theo trạng thái cho PATCH /admin/trips/{id} (đổi giờ và sức chứa).</summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminTripEditMatrixIntegrationTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset T = new(2027, 6, 10, 6, 15, 0, Vn);
    private static readonly DateTimeOffset LaterT = new(2027, 6, 10, 6, 25, 0, Vn);

    private readonly PostgresFixture _pg = postgres;

    private async Task<(TripsWebApplicationFactory Factory, HttpClient Client, User Admin)> StartAsync(DateTimeOffset now)
    {
        var admin = await SeedUserAsync(_pg, UserRole.ADMIN);
        var factory = new TripsWebApplicationFactory(_pg.ConnectionString);
        factory.TimeProvider.SetUtcNow(now.ToUniversalTime());
        return (factory, await LoginAsync(factory, admin), admin);
    }

    private Task<HttpResponseMessage> PatchAsync(HttpClient client, Guid tripId, RescheduleTripRequest body) =>
        client.PatchAsJsonAsync($"/api/v1/admin/trips/{tripId}", body, Json);

    // ---------- đổi giờ ----------

    [Fact]
    public async Task Patch_EmptyBody_Returns400()
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var trip = await SeedTripAsync(_pg, admin.Id, T);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest());

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(0, false)] // now == newT - 12h → sinh viên mất quyền hủy ngay lập tức
    [InlineData(-1, false)] // đã quá mốc 1 phút
    [InlineData(1, true)] // còn 1 phút trước mốc → được
    public async Task Patch_OpenTrip_NewDepartureMustBeMoreThan12hAway(int minutesBeforeBoundary, bool allowed)
    {
        // newT = 06:25; mốc = 18:25 hôm trước.
        var boundary = LaterT.AddHours(-12);
        var (factory, client, admin) = await StartAsync(boundary.AddMinutes(-minutesBeforeBoundary));
        await using var _ = factory;
        var trip = await SeedTripAsync(_pg, admin.Id, T);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { DepartureTime = LaterT, Reason = "Lùi giờ 10 phút" });

        if (allowed)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        else
        {
            await AssertErrorAsync(response, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
            await using var db = _pg.CreateDbContext();
            Assert.Equal(T.ToUniversalTime(), (await db.Trips.SingleAsync(t => t.Id == trip.Id)).DepartureTime);
        }
    }

    [Fact]
    public async Task Patch_OpenTrip_EarlierDepartureWithin12h_Returns400()
    {
        // now = T - 10h; đổi sang 06:00 (sớm hơn) → còn cách ~9h45 < 12h.
        var (factory, client, admin) = await StartAsync(T.AddHours(-10));
        await using var _ = factory;
        var trip = await SeedTripAsync(_pg, admin.Id, T);

        var response = await PatchAsync(client, trip.Id,
            new RescheduleTripRequest { DepartureTime = T.AddMinutes(-15), Reason = "Xuất phát sớm" });

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task Patch_SameDepartureSent_IsNoOp_NoNotificationAndKeepsReminder()
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var student = await SeedUserAsync(_pg, UserRole.STUDENT);
        var reminderAt = T.AddMinutes(-45).ToUniversalTime();
        var trip = await SeedTripAsync(_pg, admin.Id, T, reminderSentAt: reminderAt);
        await SeedBookingAsync(_pg, trip, student.Id, BookingStatus.CONFIRMED);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { DepartureTime = T, Reason = "Không đổi gì" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        Assert.Empty(await db.Notifications.Where(n => n.RelatedTripId == trip.Id).ToListAsync());
        Assert.Equal(reminderAt, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).ReminderSentAt);
    }

    [Fact]
    public async Task Patch_LockedTrip_EarlierDeparture_Returns400()
    {
        var (factory, client, admin) = await StartAsync(T.AddHours(-3));
        await using var _ = factory;
        var trip = await SeedTripAsync(_pg, admin.Id, T, status: TripStatus.LOCKED);

        var earlier = await PatchAsync(client, trip.Id,
            new RescheduleTripRequest { DepartureTime = T.AddMinutes(-5), Reason = "Dời sớm" });

        await AssertErrorAsync(earlier, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
        await using var db = _pg.CreateDbContext();
        Assert.Equal(T.ToUniversalTime(), (await db.Trips.SingleAsync(t => t.Id == trip.Id)).DepartureTime);
    }

    [Fact]
    public async Task Patch_LockedTrip_Later_StaysLockedAndNotificationSaysListIsClosed()
    {
        var (factory, client, admin) = await StartAsync(T.AddHours(-3));
        await using var _ = factory;
        var student = await SeedUserAsync(_pg, UserRole.STUDENT);
        var trip = await SeedTripAsync(_pg, admin.Id, T, status: TripStatus.LOCKED);
        await SeedBookingAsync(_pg, trip, student.Id, BookingStatus.CONFIRMED);

        var response = await PatchAsync(client, trip.Id,
            new RescheduleTripRequest { DepartureTime = LaterT, Reason = "Xe đến trễ" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        Assert.Equal(TripStatus.LOCKED, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
        var noti = await db.Notifications.SingleAsync(n => n.RelatedTripId == trip.Id);
        Assert.Equal(NotificationType.TRIP_RESCHEDULED, noti.Type);
        Assert.Contains("đã chốt", noti.Message);
    }

    [Theory]
    [InlineData(TripStatus.BOARDING, "time")]
    [InlineData(TripStatus.BOARDING, "capacity")]
    [InlineData(TripStatus.DRAFT, "time")]
    [InlineData(TripStatus.DRAFT, "capacity")]
    public async Task Patch_BoardingOrDraft_Returns409(TripStatus status, string field)
    {
        var (factory, client, admin) = await StartAsync(T.AddHours(-3));
        await using var _ = factory;
        var trip = await SeedTripAsync(_pg, admin.Id, T, status: status);
        var body = field == "time"
            ? new RescheduleTripRequest { DepartureTime = LaterT, Reason = "Thử đổi giờ" }
            : new RescheduleTripRequest { Capacity = 30 };

        var response = await PatchAsync(client, trip.Id, body);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, ErrorCodes.InvalidStateTransition);
    }

    // ---------- sức chứa ----------

    [Fact]
    public async Task Patch_LockedTrip_Capacity_Returns409()
    {
        var (factory, client, admin) = await StartAsync(T.AddHours(-3));
        await using var _ = factory;
        var vehicle = await SeedVehicleAsync(_pg, capacity: 45);
        var trip = await SeedTripAsync(_pg, admin.Id, T, status: TripStatus.LOCKED, vehicle: vehicle);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { Capacity = 42 });

        await AssertErrorAsync(response, HttpStatusCode.Conflict, ErrorCodes.InvalidStateTransition);
    }

    [Theory]
    [InlineData(46)] // vượt số ghế của xe (45)
    [InlineData(19)] // nhỏ hơn số ghế đã giữ (20)
    public async Task Patch_OpenTrip_CapacityOutsideBookedToVehicleRange_Returns400(int capacity)
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var vehicle = await SeedVehicleAsync(_pg, capacity: 45);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 40, availableSeats: 20, vehicle: vehicle);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { Capacity = capacity });

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
        await using var db = _pg.CreateDbContext();
        var unchanged = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((40, 20), (unchanged.Capacity, unchanged.AvailableSeats));
    }

    [Fact]
    public async Task Patch_OpenTrip_CapacityDecrease_ReducesAvailableSeatsButNotBelowBooked()
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var vehicle = await SeedVehicleAsync(_pg, capacity: 45);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 40, availableSeats: 20, vehicle: vehicle);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { Capacity = 20 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((20, 0), (updated.Capacity, updated.AvailableSeats)); // booked = 20 giữ nguyên
    }

    [Fact]
    public async Task Patch_OpenTrip_CapacityIncreaseWithoutWaitlist_RaisesAvailableSeats()
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var vehicle = await SeedVehicleAsync(_pg, capacity: 45);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 40, availableSeats: 39, vehicle: vehicle);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { Capacity = 45 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((45, 44), (updated.Capacity, updated.AvailableSeats));
    }

    [Fact]
    public async Task Patch_OpenTrip_CapacityIncrease_PromotesWaitlistInQueueOrder_BR14()
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var vehicle = await SeedVehicleAsync(_pg, capacity: 45);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 2, availableSeats: 0, vehicle: vehicle);
        var confirmed1 = await SeedUserAsync(_pg, UserRole.STUDENT);
        var confirmed2 = await SeedUserAsync(_pg, UserRole.STUDENT);
        var waitFirst = await SeedUserAsync(_pg, UserRole.STUDENT);
        var waitSecond = await SeedUserAsync(_pg, UserRole.STUDENT);
        await SeedBookingAsync(_pg, trip, confirmed1.Id, BookingStatus.CONFIRMED);
        await SeedBookingAsync(_pg, trip, confirmed2.Id, BookingStatus.CONFIRMED);
        var first = await SeedBookingAsync(_pg, trip, waitFirst.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        var second = await SeedBookingAsync(_pg, trip, waitSecond.Id, BookingStatus.WAITLISTED, queueSeq: 2);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { Capacity = 3 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == first.Id)).Status);
        Assert.Equal(BookingStatus.WAITLISTED, (await db.Bookings.SingleAsync(b => b.Id == second.Id)).Status);
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((3, 0), (updated.Capacity, updated.AvailableSeats));
        var noti = await db.Notifications.SingleAsync(n => n.RelatedTripId == trip.Id);
        Assert.Equal((NotificationType.WAITLIST_PROMOTED, waitFirst.Id), (noti.Type, noti.UserId));
    }

    [Fact]
    public async Task Patch_TripWithNullVehicleId_CapacityChange_Succeeds()
    {
        var (factory, client, admin) = await StartAsync(T.AddDays(-30));
        await using var _ = factory;
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 40, availableSeats: 39, vehicle: null);

        var response = await PatchAsync(client, trip.Id, new RescheduleTripRequest { Capacity = 50 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((50, 49), (updated.Capacity, updated.AvailableSeats));
    }
}

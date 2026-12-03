using System.Net;
using System.Net.Http.Json;
using FBus.Api.Common;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static FBus.Tests.Features.Trips.TripTestSupport;

namespace FBus.Tests.Features.Trips;

/// <summary>BR-04 / BR-18: PATCH /admin/trips/{id}/vehicle — đổi xe cho chuyến OPEN/LOCKED/BOARDING.</summary>
[Collection(PostgresCollection.Name)]
public sealed class AdminTripVehicleChangeIntegrationTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset T = new(2027, 7, 12, 6, 15, 0, Vn);

    private readonly PostgresFixture _pg = postgres;

    private async Task<(TripsWebApplicationFactory Factory, HttpClient Client, User Admin)> StartAsync(DateTimeOffset? now = null)
    {
        var admin = await SeedUserAsync(_pg, UserRole.ADMIN);
        var factory = new TripsWebApplicationFactory(_pg.ConnectionString);
        factory.TimeProvider.SetUtcNow((now ?? T.AddDays(-30)).ToUniversalTime());
        return (factory, await LoginAsync(factory, admin), admin);
    }

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, Guid tripId, Guid? vehicleId, string? reason = "Xe cũ báo hỏng") =>
        client.PatchAsJsonAsync(
            $"/api/v1/admin/trips/{tripId}/vehicle",
            new ChangeTripVehicleRequest { VehicleId = vehicleId, Reason = reason },
            Json);

    // ---------- bảo vệ & validation ----------

    [Fact]
    public async Task ChangeVehicle_WithoutToken_Returns401()
    {
        var (factory, _, _) = await StartAsync();
        await using var _f = factory;
        using var anonymous = factory.CreateClient();

        var response = await ChangeAsync(anonymous, Guid.NewGuid(), Guid.NewGuid());

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task ChangeVehicle_NonAdmin_Returns403(UserRole role)
    {
        var (factory, _, _) = await StartAsync();
        await using var _f = factory;
        using var client = await LoginAsync(factory, await SeedUserAsync(_pg, role));

        var response = await ChangeAsync(client, Guid.NewGuid(), Guid.NewGuid());

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task ChangeVehicle_UnknownTripOrVehicle_Returns404()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg);
        var trip = await SeedTripAsync(_pg, admin.Id, T, vehicle: old);

        var noTrip = await ChangeAsync(client, Guid.NewGuid(), old.Id);
        var noVehicle = await ChangeAsync(client, trip.Id, Guid.NewGuid());

        await AssertErrorAsync(noTrip, HttpStatusCode.NotFound, ErrorCodes.ResourceNotFound);
        await AssertErrorAsync(noVehicle, HttpStatusCode.NotFound, ErrorCodes.ResourceNotFound);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("TOO_LONG")]
    public async Task ChangeVehicle_MissingBlankOrTooLongReason_Returns400(string? reason)
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg);
        var next = await SeedVehicleAsync(_pg);
        var trip = await SeedTripAsync(_pg, admin.Id, T, vehicle: old);

        var response = await ChangeAsync(client, trip.Id, next.Id, reason == "TOO_LONG" ? new string('r', 501) : reason);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(TripStatus.DRAFT)]
    [InlineData(TripStatus.COMPLETED)]
    [InlineData(TripStatus.CANCELLED)]
    public async Task ChangeVehicle_DraftCompletedOrCancelled_Returns409(TripStatus status)
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg);
        var next = await SeedVehicleAsync(_pg);
        var trip = await SeedTripAsync(_pg, admin.Id, T, status: status, vehicle: old);

        var response = await ChangeAsync(client, trip.Id, next.Id);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task ChangeVehicle_InactiveWrongStopOrSameVehicle_Returns400()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg);
        var inactive = await SeedVehicleAsync(_pg, isActive: false);
        var wrongStop = await SeedVehicleAsync(_pg, assignedStopId: StopConfiguration.VinhomesId);
        var trip = await SeedTripAsync(_pg, admin.Id, T, vehicle: old);

        foreach (var vehicleId in new[] { inactive.Id, wrongStop.Id, old.Id })
        {
            var response = await ChangeAsync(client, trip.Id, vehicleId);
            await AssertErrorAsync(response, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
        }
    }

    [Fact]
    public async Task ChangeVehicle_SmallerThanBookedSeats_Returns400_ButEqualToBookedIsAllowed()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg, capacity: 45);
        var tooSmall = await SeedVehicleAsync(_pg, capacity: 19);
        var exact = await SeedVehicleAsync(_pg, capacity: 20);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 45, availableSeats: 25, vehicle: old); // booked = 20

        var rejected = await ChangeAsync(client, trip.Id, tooSmall.Id);
        var accepted = await ChangeAsync(client, trip.Id, exact.Id);

        await AssertErrorAsync(rejected, HttpStatusCode.BadRequest, ErrorCodes.ValidationError);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((20, 0, exact.Id), (updated.Capacity, updated.AvailableSeats, updated.VehicleId));
    }

    [Fact]
    public async Task ChangeVehicle_VehicleBusyInSameSlot_Returns409VehicleConflict_AndKeepsOldVehicle()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg);
        var busy = await SeedVehicleAsync(_pg);
        var trip = await SeedTripAsync(_pg, admin.Id, T, vehicle: old);
        await SeedTripAsync(_pg, admin.Id, T.AddMinutes(5), vehicle: busy); // cùng ngày/slot/chiều

        var response = await ChangeAsync(client, trip.Id, busy.Id);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, ErrorCodes.VehicleConflict);
        await using var db = _pg.CreateDbContext();
        Assert.Equal(old.Id, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).VehicleId);
    }

    // ---------- hiệu ứng ----------

    [Fact]
    public async Task ChangeVehicle_Open_Larger_PromotesWaitlistAndNotifiesEveryActiveTicket()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg, capacity: 2);
        var next = await SeedVehicleAsync(_pg, capacity: 3);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 2, availableSeats: 0, vehicle: old);
        var s1 = await SeedUserAsync(_pg, UserRole.STUDENT);
        var s2 = await SeedUserAsync(_pg, UserRole.STUDENT);
        var w1 = await SeedUserAsync(_pg, UserRole.STUDENT);
        var w2 = await SeedUserAsync(_pg, UserRole.STUDENT);
        var cancelled = await SeedUserAsync(_pg, UserRole.STUDENT);
        await SeedBookingAsync(_pg, trip, s1.Id, BookingStatus.CONFIRMED);
        await SeedBookingAsync(_pg, trip, s2.Id, BookingStatus.CONFIRMED);
        var first = await SeedBookingAsync(_pg, trip, w1.Id, BookingStatus.WAITLISTED, queueSeq: 1);
        var second = await SeedBookingAsync(_pg, trip, w2.Id, BookingStatus.WAITLISTED, queueSeq: 2);
        await SeedBookingAsync(_pg, trip, cancelled.Id, BookingStatus.CANCELLED);

        var response = await ChangeAsync(client, trip.Id, next.Id, "Xe 2 chỗ hỏng, đổi xe 3 chỗ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<TripSummaryResponse>>(Json);
        Assert.NotNull(body);
        Assert.Equal(next.Id, body.Data.Vehicle?.Id);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((next.Id, 3, 0, $"{next.Name} ({next.LicensePlate})"),
            (updated.VehicleId, updated.Capacity, updated.AvailableSeats, updated.VehicleLabel));
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == first.Id)).Status);
        Assert.Equal(BookingStatus.WAITLISTED, (await db.Bookings.SingleAsync(b => b.Id == second.Id)).Status);

        var changed = await db.Notifications
            .Where(n => n.RelatedTripId == trip.Id && n.Type == NotificationType.TRIP_VEHICLE_CHANGED)
            .ToListAsync();
        Assert.Equal(new[] { s1.Id, s2.Id, w1.Id, w2.Id }.Order(), changed.Select(n => n.UserId).Order());
        Assert.All(changed, n => Assert.Contains(next.LicensePlate, n.Message));
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id && n.Type == NotificationType.WAITLIST_PROMOTED));
    }

    [Fact]
    public async Task ChangeVehicle_LockedTrip_Larger_RaisesAvailableSeats_StaysLocked_NoPromotion_NewBookingStill422()
    {
        // Xe 30 chỗ hư ở LOCKED → Admin đổi xe dự phòng 45 chỗ: ghế trống +15 nhưng không ai được đẩy, không mở đặt chỗ.
        var departure = new DateTimeOffset(2027, 7, 12, 6, 15, 0, Vn);
        var (factory, client, admin) = await StartAsync(departure.AddHours(-3)); // đã quá T-12h
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg, capacity: 30);
        var backup = await SeedVehicleAsync(_pg, capacity: 45, backup: true);
        var trip = await SeedTripAsync(_pg, admin.Id, departure, status: TripStatus.LOCKED, capacity: 30, availableSeats: 5, vehicle: old);
        var waiting = await SeedUserAsync(_pg, UserRole.STUDENT);
        var waitlisted = await SeedBookingAsync(_pg, trip, waiting.Id, BookingStatus.WAITLISTED, queueSeq: 1);

        var response = await ChangeAsync(client, trip.Id, backup.Id, "Xe 30 chỗ hỏng, dùng xe dự phòng 45 chỗ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using (var db = _pg.CreateDbContext())
        {
            var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
            Assert.Equal((TripStatus.LOCKED, 45, 20, backup.Id), (updated.Status, updated.Capacity, updated.AvailableSeats, updated.VehicleId));
            Assert.Equal(BookingStatus.WAITLISTED, (await db.Bookings.SingleAsync(b => b.Id == waitlisted.Id)).Status);
            Assert.Equal(0, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id && n.Type == NotificationType.WAITLIST_PROMOTED));
        }

        var newcomer = await SeedUserAsync(_pg, UserRole.STUDENT);
        using var studentClient = await LoginAsync(factory, newcomer);
        var booking = await studentClient.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/bookings", new CreateBookingRequest(false), Json);
        await AssertErrorAsync(booking, HttpStatusCode.UnprocessableEntity, ErrorCodes.BookingWindowClosed);
    }

    [Fact]
    public async Task ChangeVehicle_BoardingTrip_Larger_Allowed_NoPromotion()
    {
        var (factory, client, admin) = await StartAsync(T.AddMinutes(-20));
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg, capacity: 30);
        var next = await SeedVehicleAsync(_pg, capacity: 40);
        var trip = await SeedTripAsync(_pg, admin.Id, T, status: TripStatus.BOARDING, capacity: 30, availableSeats: 10, vehicle: old);
        var waiting = await SeedUserAsync(_pg, UserRole.STUDENT);
        await SeedBookingAsync(_pg, trip, waiting.Id, BookingStatus.WAITLISTED, queueSeq: 1);

        var response = await ChangeAsync(client, trip.Id, next.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((TripStatus.BOARDING, 40, 20), (updated.Status, updated.Capacity, updated.AvailableSeats));
        Assert.Equal(0, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id && n.Type == NotificationType.WAITLIST_PROMOTED));
    }

    [Fact]
    public async Task ChangeVehicle_BackupVehicle_IsAllowed()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var old = await SeedVehicleAsync(_pg);
        var backup = await SeedVehicleAsync(_pg, backup: true);
        var trip = await SeedTripAsync(_pg, admin.Id, T, vehicle: old);

        var response = await ChangeAsync(client, trip.Id, backup.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ChangeVehicle_TripWithNullVehicleId_Succeeds()
    {
        var (factory, client, admin) = await StartAsync();
        await using var _f = factory;
        var next = await SeedVehicleAsync(_pg, capacity: 45);
        var trip = await SeedTripAsync(_pg, admin.Id, T, capacity: 40, availableSeats: 40, vehicle: null);

        var response = await ChangeAsync(client, trip.Id, next.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _pg.CreateDbContext();
        var updated = await db.Trips.SingleAsync(t => t.Id == trip.Id);
        Assert.Equal((next.Id, 45, 45), (updated.VehicleId, updated.Capacity, updated.AvailableSeats));
    }
}

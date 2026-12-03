using FBus.Api.BackgroundJobs;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.BackgroundJobs;

[Collection(PostgresCollection.Name)]
public class PickupReminderWorkerTests(PostgresFixture fixture)
{
    // Năm 2033 để worker (quét toàn bảng trips) không đụng chuyến của test khác trong DB dùng chung.
    private static readonly DateTimeOffset Now = new(2033, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DueTrip_RemindsOnlyConfirmedTicketsAndMarksReminderSent()
    {
        var trip = await SeedTripAsync(Now.AddMinutes(30));
        var confirmed1 = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        var confirmed2 = await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.WAITLISTED, queueSeq: 1);
        await SeedTicketAsync(trip, BookingStatus.CANCELLED);
        await SeedTicketAsync(trip, BookingStatus.EXPIRED);

        var reminded = await CreateWorker(Now).RemindDueTripsAsync();

        Assert.Equal(1, reminded);
        await using var db = fixture.CreateDbContext();
        var notifications = await db.Notifications.Where(n => n.RelatedTripId == trip.Id).ToListAsync();
        Assert.Equal(2, notifications.Count);
        Assert.All(notifications, n =>
        {
            Assert.Equal(NotificationType.PICKUP_REMINDER, n.Type);
            Assert.False(n.IsRead);
            Assert.Equal(Now, n.CreatedAt);
            Assert.True(n.Title.Length <= 150 && n.Message.Length <= 500);
            Assert.Contains(trip.TripCode, n.Message);
            Assert.Contains("07:30 01/03/2033", n.Message); // 00:30 UTC = 07:30 giờ Việt Nam
        });
        Assert.Equal(
            new[] { (confirmed1.StudentId, confirmed1.Id), (confirmed2.StudentId, confirmed2.Id) }.OrderBy(x => x.Item1),
            notifications.Select(n => (n.UserId, n.RelatedBookingId!.Value)).OrderBy(x => x.Item1));
        Assert.Equal(Now, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).ReminderSentAt);
    }

    [Fact]
    public async Task DepartureExactly45MinutesAway_IsRemindedButOneSecondLaterIsNot()
    {
        var atBoundary = await SeedTripAsync(Now.AddMinutes(45));
        await SeedTicketAsync(atBoundary, BookingStatus.CONFIRMED);
        var beyond = await SeedTripAsync(Now.AddMinutes(45).AddSeconds(1));
        await SeedTicketAsync(beyond, BookingStatus.CONFIRMED);

        await CreateWorker(Now).RemindDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.RelatedTripId == atBoundary.Id));
        Assert.Equal(0, await db.Notifications.CountAsync(n => n.RelatedTripId == beyond.Id));
        Assert.Null((await db.Trips.SingleAsync(t => t.Id == beyond.Id)).ReminderSentAt);
    }

    [Fact]
    public async Task TripAlreadyDepartedOrDepartingNow_IsSkipped()
    {
        var departingNow = await SeedTripAsync(Now);
        await SeedTicketAsync(departingNow, BookingStatus.CONFIRMED);
        var departed = await SeedTripAsync(Now.AddMinutes(-10));
        await SeedTicketAsync(departed, BookingStatus.CONFIRMED);

        await CreateWorker(Now).RemindDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.False(await db.Notifications.AnyAsync(n => n.RelatedTripId == departingNow.Id || n.RelatedTripId == departed.Id));
    }

    [Theory]
    [InlineData(TripStatus.DRAFT, false)]
    [InlineData(TripStatus.OPEN, true)]
    [InlineData(TripStatus.LOCKED, true)]
    [InlineData(TripStatus.BOARDING, false)]
    [InlineData(TripStatus.COMPLETED, false)]
    [InlineData(TripStatus.CANCELLED, false)]
    public async Task OnlyOpenOrLockedTripsAreReminded(TripStatus status, bool expectReminder)
    {
        var trip = await SeedTripAsync(Now.AddMinutes(20), status);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);

        await CreateWorker(Now).RemindDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(expectReminder ? 1 : 0, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id));
    }

    [Fact]
    public async Task RunRepeatedly_DoesNotDuplicateNotifications()
    {
        var trip = await SeedTripAsync(Now.AddMinutes(40));
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        var time = new FakeTimeProvider(Now);
        var worker = CreateWorker(time);

        var first = await worker.RemindDueTripsAsync();
        time.Advance(PickupReminderWorker.Interval);
        var second = await worker.RemindDueTripsAsync();
        time.Advance(PickupReminderWorker.Interval);
        var third = await worker.RemindDueTripsAsync();

        Assert.Equal((1, 0, 0), (first, second, third));
        await using var db = fixture.CreateDbContext();
        Assert.Equal(2, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id));
    }

    [Fact]
    public async Task TwoWorkersRunningConcurrently_SendEachReminderOnce()
    {
        var trip = await SeedTripAsync(Now.AddMinutes(25));
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);
        var a = CreateWorker(Now);
        var b = CreateWorker(Now);

        var results = await Task.WhenAll(a.RemindDueTripsAsync(), b.RemindDueTripsAsync());

        Assert.Equal(1, results.Sum());
        await using var db = fixture.CreateDbContext();
        Assert.Equal(3, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id));
    }

    [Fact]
    public async Task TripAlreadyReminded_IsSkipped()
    {
        var trip = await SeedTripAsync(Now.AddMinutes(30), reminderSentAt: Now.AddMinutes(-5));
        await SeedTicketAsync(trip, BookingStatus.CONFIRMED);

        var reminded = await CreateWorker(Now).RemindDueTripsAsync();

        Assert.Equal(0, reminded);
        await using var db = fixture.CreateDbContext();
        Assert.False(await db.Notifications.AnyAsync(n => n.RelatedTripId == trip.Id));
    }

    private PickupReminderWorker CreateWorker(DateTimeOffset now) => CreateWorker(new FakeTimeProvider(now));

    private PickupReminderWorker CreateWorker(TimeProvider time)
    {
        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => AppDbContext.Configure(o, fixture.ConnectionString))
            .BuildServiceProvider();
        return new PickupReminderWorker(
            services.GetRequiredService<IServiceScopeFactory>(), time, NullLogger<PickupReminderWorker>.Instance);
    }

    private async Task<Trip> SeedTripAsync(
        DateTimeOffset departure, TripStatus status = TripStatus.OPEN, DateTimeOffset? reminderSentAt = null)
    {
        await using var db = fixture.CreateDbContext();
        var admin = NewUser(UserRole.ADMIN);
        db.Users.Add(admin);
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = DateOnly.FromDateTime(departure.UtcDateTime),
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.VinhomesId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departure,
            Capacity = 45,
            AvailableSeats = 45,
            Status = status,
            ReminderSentAt = reminderSentAt,
            CreatedBy = admin.Id
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Booking> SeedTicketAsync(Trip trip, BookingStatus status, int? queueSeq = null)
    {
        await using var db = fixture.CreateDbContext();
        var student = NewUser(UserRole.STUDENT);
        db.Users.Add(student);
        var ticket = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = student.Id,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = status,
            QueueSeq = queueSeq
        };
        db.Bookings.Add(ticket);
        await db.SaveChangesAsync();
        return ticket;
    }

    private static User NewUser(UserRole role) => new()
    {
        Id = Guid.NewGuid(),
        Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
        FullName = $"Test {role}",
        Role = role,
        StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null
    };
}

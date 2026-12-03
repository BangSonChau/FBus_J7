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
public class TripLockWorkerTests(PostgresFixture fixture)
{
    // Năm 2032 để không đụng trip của test khác trong DB dùng chung.
    private static readonly DateTimeOffset Now = new(2032, 3, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DueTrip_LocksTripExpiresWaitlistAndKeepsConfirmed()
    {
        var (trip, confirmed, waitlisted) = await SeedTripAsync(Now.AddHours(11));
        var worker = CreateWorker(Now);

        await worker.LockDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(TripStatus.LOCKED, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
        Assert.Equal(BookingStatus.CONFIRMED, (await db.Bookings.SingleAsync(b => b.Id == confirmed.Id)).Status);
        var bookings = await db.Bookings.Where(b => waitlisted.Select(w => w.Id).Contains(b.Id)).ToListAsync();
        Assert.All(bookings, b => Assert.Equal(BookingStatus.EXPIRED, b.Status));

        var notifications = await db.Notifications.Where(n => n.RelatedTripId == trip.Id).ToListAsync();
        Assert.Equal(waitlisted.Count, notifications.Count);
        Assert.All(notifications, n => Assert.Equal(NotificationType.WAITLIST_EXPIRED, n.Type));
        Assert.Equal(
            waitlisted.Select(w => (w.StudentId, (Guid?)w.Id)).OrderBy(x => x.StudentId),
            notifications.Select(n => (n.UserId, n.RelatedBookingId)).OrderBy(x => x.UserId));
        Assert.DoesNotContain(notifications, n => n.UserId == confirmed.StudentId);
    }

    [Fact]
    public async Task DraftTripPastCutoff_IsNotLockedAndKeepsItsWaitlist()
    {
        var (trip, _, waitlisted) = await SeedTripAsync(Now.AddHours(11));
        await using (var seedDb = fixture.CreateDbContext())
        {
            (await seedDb.Trips.SingleAsync(t => t.Id == trip.Id)).Status = TripStatus.DRAFT;
            await seedDb.SaveChangesAsync();
        }

        await CreateWorker(Now).LockDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(TripStatus.DRAFT, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
        var bookings = await db.Bookings.Where(b => waitlisted.Select(w => w.Id).Contains(b.Id)).ToListAsync();
        Assert.All(bookings, b => Assert.Equal(BookingStatus.WAITLISTED, b.Status));
        Assert.Empty(await db.Notifications.Where(n => n.RelatedTripId == trip.Id).ToListAsync());
    }

    [Fact]
    public async Task TripExactlyAtCutoff_IsLocked()
    {
        var (trip, _, _) = await SeedTripAsync(Now.AddHours(12));

        await CreateWorker(Now).LockDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(TripStatus.LOCKED, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
    }

    [Fact]
    public async Task TripBeforeCutoff_StaysOpenWithWaitlist()
    {
        var (trip, _, waitlisted) = await SeedTripAsync(Now.AddHours(12).AddMinutes(1));

        await CreateWorker(Now).LockDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(TripStatus.OPEN, (await db.Trips.SingleAsync(t => t.Id == trip.Id)).Status);
        var statuses = await db.Bookings.Where(b => waitlisted.Select(w => w.Id).Contains(b.Id)).Select(b => b.Status).ToListAsync();
        Assert.All(statuses, s => Assert.Equal(BookingStatus.WAITLISTED, s));
        Assert.False(await db.Notifications.AnyAsync(n => n.RelatedTripId == trip.Id));
    }

    [Fact]
    public async Task RunRepeatedly_DoesNotDuplicateNotifications()
    {
        var (trip, _, waitlisted) = await SeedTripAsync(Now.AddHours(1));
        var time = new FakeTimeProvider(Now);
        var worker = CreateWorker(time);

        await worker.LockDueTripsAsync();
        time.Advance(TripLockWorker.Interval);
        await worker.LockDueTripsAsync();
        time.Advance(TripLockWorker.Interval);
        await worker.LockDueTripsAsync();

        await using var db = fixture.CreateDbContext();
        Assert.Equal(waitlisted.Count, await db.Notifications.CountAsync(n => n.RelatedTripId == trip.Id));
    }

    private TripLockWorker CreateWorker(DateTimeOffset now) => CreateWorker(new FakeTimeProvider(now));

    private TripLockWorker CreateWorker(TimeProvider time)
    {
        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => AppDbContext.Configure(o, fixture.ConnectionString))
            .BuildServiceProvider();
        return new TripLockWorker(
            services.GetRequiredService<IServiceScopeFactory>(), time, NullLogger<TripLockWorker>.Instance);
    }

    /// <summary>Chuyến đã đầy: 1 vé CONFIRMED + 2 vé WAITLISTED.</summary>
    private async Task<(Trip Trip, Booking Confirmed, List<Booking> Waitlisted)> SeedTripAsync(DateTimeOffset departure)
    {
        await using var db = fixture.CreateDbContext();
        var admin = NewUser(UserRole.ADMIN);
        var students = Enumerable.Range(0, 3).Select(_ => NewUser(UserRole.STUDENT)).ToList();
        db.Users.Add(admin);
        db.Users.AddRange(students);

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
            Capacity = 1,
            AvailableSeats = 0,
            NextQueueSeq = 3,
            Status = TripStatus.OPEN,
            CreatedBy = admin.Id
        };
        db.Trips.Add(trip);

        var confirmed = NewBooking(trip, students[0].Id, BookingStatus.CONFIRMED, null);
        var waitlisted = new List<Booking>
        {
            NewBooking(trip, students[1].Id, BookingStatus.WAITLISTED, 1),
            NewBooking(trip, students[2].Id, BookingStatus.WAITLISTED, 2)
        };
        db.Bookings.Add(confirmed);
        db.Bookings.AddRange(waitlisted);
        await db.SaveChangesAsync();
        return (trip, confirmed, waitlisted);
    }

    private static User NewUser(UserRole role) => new()
    {
        Id = Guid.NewGuid(),
        Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
        FullName = $"Test {role}",
        Role = role,
        StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null
    };

    private static Booking NewBooking(Trip trip, Guid studentId, BookingStatus status, int? queueSeq) => new()
    {
        Id = Guid.NewGuid(),
        TripId = trip.Id,
        StudentId = studentId,
        ServiceDate = trip.ServiceDate,
        SlotKey = trip.SlotKey,
        Direction = trip.Direction,
        Status = status,
        QueueSeq = queueSeq
    };
}

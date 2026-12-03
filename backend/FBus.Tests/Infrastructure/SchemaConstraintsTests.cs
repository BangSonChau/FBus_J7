using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace FBus.Tests.Infrastructure;

[Collection(PostgresCollection.Name)]
public class SchemaConstraintsTests(PostgresFixture fixture)
{
    [Fact]
    public async Task SeededStops_AfterMigration_ContainsAllFourStops()
    {
        await using var db = fixture.CreateDbContext();

        var stops = await db.Stops.AsNoTracking().ToListAsync();

        Assert.Equal(4, stops.Count);
        Assert.Contains(stops, s => s.Code == "FPTU_HCM" && s.IsCampus && s.IsActive);
        Assert.Contains(stops, s => s.Code == "VINHOMES" && !s.IsCampus && s.IsActive);
        Assert.Contains(stops, s => s.Code == "KTX_DHQG" && !s.IsCampus && s.IsActive);
        Assert.Contains(stops, s => s.Code == "DH_GTVT" && !s.IsCampus && s.IsActive);
    }

    [Fact]
    public async Task Trip_NegativeAvailableSeats_RejectedByCheckConstraint()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);

        db.Trips.Add(BuildTrip(admin.Id, capacity: 10, availableSeats: -1));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task Trip_AvailableSeatsExceedsCapacity_RejectedByCheckConstraint()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);

        db.Trips.Add(BuildTrip(admin.Id, capacity: 10, availableSeats: 11));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task Trip_ZeroCapacity_RejectedByCheckConstraint()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);

        db.Trips.Add(BuildTrip(admin.Id, capacity: 0, availableSeats: 0));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task Trip_SameOriginAndDestinationStop_RejectedByCheckConstraint()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);

        var trip = BuildTrip(admin.Id, capacity: 10, availableSeats: 10);
        trip.DestinationStopId = trip.OriginStopId;
        db.Trips.Add(trip);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Theory]
    [InlineData(BookingStatus.CONFIRMED, BookingStatus.CONFIRMED)]
    [InlineData(BookingStatus.CONFIRMED, BookingStatus.WAITLISTED)]
    [InlineData(BookingStatus.WAITLISTED, BookingStatus.WAITLISTED)]
    public async Task Booking_TwoActiveInSameSlotAndDirection_RejectedByPartialUniqueIndex(
        BookingStatus firstStatus,
        BookingStatus secondStatus)
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var student = await CreateUserAsync(db, UserRole.STUDENT);

        var serviceDate = new DateOnly(2026, 12, 10);
        var trip1 = BuildTrip(admin.Id, serviceDate: serviceDate, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        var trip2 = BuildTrip(admin.Id, serviceDate: serviceDate, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        db.Trips.AddRange(trip1, trip2);
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(trip1, student.Id, firstStatus, firstStatus == BookingStatus.WAITLISTED ? 1 : null));
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(trip2, student.Id, secondStatus, secondStatus == BookingStatus.WAITLISTED ? 1 : null));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
        Assert.Equal("ux_bookings_active_slot", pgEx.ConstraintName);
    }

    [Fact]
    public async Task Booking_OppositeDirectionInSameSlot_Allowed()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var student = await CreateUserAsync(db, UserRole.STUDENT);

        var serviceDate = new DateOnly(2026, 12, 11);
        var toCampus = BuildTrip(admin.Id, serviceDate: serviceDate, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        var fromCampus = BuildTrip(admin.Id, serviceDate: serviceDate, slotKey: "SLOT_1_MORNING", direction: TripDirection.FROM_CAMPUS);
        db.Trips.AddRange(toCampus, fromCampus);
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(toCampus, student.Id, BookingStatus.CONFIRMED));
        db.Bookings.Add(BuildBooking(fromCampus, student.Id, BookingStatus.CONFIRMED));
        await db.SaveChangesAsync();

        var count = await db.Bookings.CountAsync(b => b.StudentId == student.Id);
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Booking_NewActiveAfterCancelledInSameSlot_Allowed()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var student = await CreateUserAsync(db, UserRole.STUDENT);

        var serviceDate = new DateOnly(2026, 12, 12);
        var trip1 = BuildTrip(admin.Id, serviceDate: serviceDate, slotKey: "SLOT_2_MORNING", direction: TripDirection.TO_CAMPUS);
        var trip2 = BuildTrip(admin.Id, serviceDate: serviceDate, slotKey: "SLOT_2_MORNING", direction: TripDirection.TO_CAMPUS);
        db.Trips.AddRange(trip1, trip2);
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(trip1, student.Id, BookingStatus.CANCELLED));
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(trip2, student.Id, BookingStatus.CONFIRMED));
        await db.SaveChangesAsync();

        var activeCount = await db.Bookings.CountAsync(b => b.StudentId == student.Id && b.Status == BookingStatus.CONFIRMED);
        Assert.Equal(1, activeCount);
    }

    [Fact]
    public async Task DatabaseSeeder_ConfiguredEmails_SeedsIdempotentlyAndCreatesSampleTrips()
    {
        await using var db = fixture.CreateDbContext();
        var fakeTime = new FakeTimeProvider(new DateTimeOffset(2030, 5, 1, 10, 0, 0, TimeSpan.FromHours(7)));
        var adminEmail = $"admin-{Guid.NewGuid():N}@gmail.com";
        var coordEmail = $"coord-{Guid.NewGuid():N}@gmail.com";

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:AdminEmails"] = $"{adminEmail}, {adminEmail}",
                ["Seed:CoordinatorEmails"] = coordEmail
            })
            .Build();

        await DatabaseSeeder.SeedAsync(db, config, fakeTime);
        await DatabaseSeeder.SeedAsync(db, config, fakeTime);

        var adminCount = await db.Users.CountAsync(u => u.Email == adminEmail && u.Role == UserRole.ADMIN);
        var coordCount = await db.Users.CountAsync(u => u.Email == coordEmail && u.Role == UserRole.COORDINATOR);
        var sampleDate = new DateOnly(2030, 5, 1).AddDays(DatabaseSeeder.SampleTripDaysAhead);
        var sampleTrips = await db.Trips.CountAsync(t => t.ServiceDate == sampleDate);

        Assert.Equal(1, adminCount);
        Assert.Equal(1, coordCount);
        Assert.Equal(3, sampleTrips);
    }

    [Fact]
    public async Task DatabaseSeeder_EmailAlreadySignedInAsStudent_PromotedToConfiguredRole()
    {
        await using var db = fixture.CreateDbContext();
        var student = await CreateUserAsync(db, UserRole.STUDENT);
        var fakeTime = new FakeTimeProvider(new DateTimeOffset(2030, 7, 1, 10, 0, 0, TimeSpan.FromHours(7)));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:CoordinatorEmails"] = student.Email.ToUpperInvariant() })
            .Build();

        await DatabaseSeeder.SeedAsync(db, config, fakeTime);

        await using var check = fixture.CreateDbContext();
        var role = await check.Users.Where(u => u.Id == student.Id).Select(u => u.Role).SingleAsync();
        Assert.Equal(UserRole.COORDINATOR, role);
    }

    [Fact]
    public async Task Booking_DuplicateQueueSeqInSameTrip_RejectedByUniqueIndex()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var s1 = await CreateUserAsync(db, UserRole.STUDENT);
        var s2 = await CreateUserAsync(db, UserRole.STUDENT);
        var trip = BuildTrip(admin.Id, serviceDate: new DateOnly(2026, 12, 13));
        db.Trips.Add(trip);
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(trip, s1.Id, BookingStatus.WAITLISTED, 1));
        await db.SaveChangesAsync();

        db.Bookings.Add(BuildBooking(trip, s2.Id, BookingStatus.WAITLISTED, 1));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal("ux_bookings_trip_queue_seq", pgEx.ConstraintName);
    }

    [Fact]
    public async Task Notification_WithRelatedTripAndBooking_PersistsWithDefaults()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var student = await CreateUserAsync(db, UserRole.STUDENT);
        var trip = BuildTrip(admin.Id, serviceDate: new DateOnly(2026, 12, 14));
        db.Trips.Add(trip);
        var booking = BuildBooking(trip, student.Id, BookingStatus.CONFIRMED);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        var id = Guid.NewGuid();
        db.Notifications.Add(new Notification
        {
            Id = id,
            UserId = student.Id,
            Type = NotificationType.WAITLIST_PROMOTED,
            Title = new string('t', 150),
            Message = new string('m', 500),
            RelatedTripId = trip.Id,
            RelatedBookingId = booking.Id
        });
        await db.SaveChangesAsync();

        await using var check = fixture.CreateDbContext();
        var saved = await check.Notifications.AsNoTracking().SingleAsync(n => n.Id == id);
        Assert.Equal(NotificationType.WAITLIST_PROMOTED, saved.Type);
        Assert.False(saved.IsRead);
        Assert.NotEqual(default, saved.CreatedAt);
    }

    [Fact]
    public async Task Notification_UnknownUser_RejectedByForeignKey()
    {
        await using var db = fixture.CreateDbContext();

        db.Notifications.Add(BuildNotification(Guid.NewGuid()));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, pgEx.SqlState);
        Assert.Equal("fk_notifications_users_user_id", pgEx.ConstraintName);
    }

    [Theory]
    [InlineData("fk_notifications_trips_related_trip_id")]
    [InlineData("fk_notifications_bookings_related_booking_id")]
    public async Task Notification_UnknownRelatedEntity_RejectedByForeignKey(string constraint)
    {
        await using var db = fixture.CreateDbContext();
        var student = await CreateUserAsync(db, UserRole.STUDENT);

        var notification = BuildNotification(student.Id);
        if (constraint.Contains("trips"))
            notification.RelatedTripId = Guid.NewGuid();
        else
            notification.RelatedBookingId = Guid.NewGuid();
        db.Notifications.Add(notification);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(constraint, pgEx.ConstraintName);
    }

    [Fact]
    public async Task Notification_TitleOver150Chars_RejectedByColumnLength()
    {
        await using var db = fixture.CreateDbContext();
        var student = await CreateUserAsync(db, UserRole.STUDENT);

        var notification = BuildNotification(student.Id);
        notification.Title = new string('t', 151);
        db.Notifications.Add(notification);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, pgEx.SqlState);
    }

    [Fact]
    public async Task Notification_MessageOver500Chars_RejectedByColumnLength()
    {
        await using var db = fixture.CreateDbContext();
        var student = await CreateUserAsync(db, UserRole.STUDENT);

        var notification = BuildNotification(student.Id);
        notification.Message = new string('m', 501);
        db.Notifications.Add(notification);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, pgEx.SqlState);
    }

    [Fact]
    public async Task NoShowViolation_ValidRecord_PersistsWithDefaultOccurredAt()
    {
        await using var db = fixture.CreateDbContext();
        var (student, trip, booking) = await SeedNoShowBookingAsync(db, new DateOnly(2026, 12, 20));

        var id = Guid.NewGuid();
        db.NoShowViolations.Add(new NoShowViolation
        {
            Id = id,
            StudentId = student.Id,
            BookingId = booking.Id,
            TripId = trip.Id
        });
        await db.SaveChangesAsync();

        await using var check = fixture.CreateDbContext();
        var saved = await check.NoShowViolations.AsNoTracking().SingleAsync(v => v.Id == id);
        Assert.Equal((student.Id, booking.Id, trip.Id), (saved.StudentId, saved.BookingId, saved.TripId));
        Assert.NotEqual(default, saved.OccurredAt);
    }

    [Fact]
    public async Task NoShowViolation_SecondRecordForSameBooking_RejectedByUniqueIndex()
    {
        await using var db = fixture.CreateDbContext();
        var (student, trip, booking) = await SeedNoShowBookingAsync(db, new DateOnly(2026, 12, 21));
        db.NoShowViolations.Add(BuildViolation(student.Id, booking.Id, trip.Id));
        await db.SaveChangesAsync();

        db.NoShowViolations.Add(BuildViolation(student.Id, booking.Id, trip.Id));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
        Assert.Equal("ix_no_show_violations_booking_id", pgEx.ConstraintName);
    }

    [Theory]
    [InlineData("student", "fk_no_show_violations_users_student_id")]
    [InlineData("booking", "fk_no_show_violations_bookings_booking_id")]
    [InlineData("trip", "fk_no_show_violations_trips_trip_id")]
    public async Task NoShowViolation_UnknownReference_RejectedByForeignKey(string missing, string constraint)
    {
        await using var db = fixture.CreateDbContext();
        var (student, trip, booking) = await SeedNoShowBookingAsync(db, new DateOnly(2026, 12, 22));

        db.NoShowViolations.Add(BuildViolation(
            missing == "student" ? Guid.NewGuid() : student.Id,
            missing == "booking" ? Guid.NewGuid() : booking.Id,
            missing == "trip" ? Guid.NewGuid() : trip.Id));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, pgEx.SqlState);
        Assert.Equal(constraint, pgEx.ConstraintName);
    }

    [Fact]
    public async Task DatabaseSeeder_UnconfiguredEmails_DoesNotThrow()
    {
        await using var db = fixture.CreateDbContext();
        var fakeTime = new FakeTimeProvider(new DateTimeOffset(2030, 6, 1, 10, 0, 0, TimeSpan.FromHours(7)));
        var config = new ConfigurationBuilder().Build();

        var exception = await Record.ExceptionAsync(() => DatabaseSeeder.SeedAsync(db, config, fakeTime));

        Assert.Null(exception);
    }

    private static async Task<User> CreateUserAsync(AppDbContext db, UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Test {role}",
            Role = role,
            StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static Trip BuildTrip(
        Guid createdBy,
        int capacity = 45,
        int availableSeats = 45,
        DateOnly? serviceDate = null,
        string slotKey = "SLOT_1_MORNING",
        TripDirection direction = TripDirection.TO_CAMPUS)
    {
        var date = serviceDate ?? new DateOnly(2026, 12, 10);
        return new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = date,
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.VinhomesId : StopConfiguration.FptuHcmId,
            DestinationStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.FptuHcmId : StopConfiguration.VinhomesId,
            DepartureTime = new DateTimeOffset(date.ToDateTime(new TimeOnly(6, 30)), TimeSpan.FromHours(7)).ToUniversalTime(),
            Capacity = capacity,
            AvailableSeats = availableSeats,
            Status = TripStatus.OPEN,
            CreatedBy = createdBy
        };
    }

    private static NoShowViolation BuildViolation(Guid studentId, Guid bookingId, Guid tripId) =>
        new() { Id = Guid.NewGuid(), StudentId = studentId, BookingId = bookingId, TripId = tripId };

    private static async Task<(User Student, Trip Trip, Booking Booking)> SeedNoShowBookingAsync(
        AppDbContext db, DateOnly serviceDate)
    {
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var student = await CreateUserAsync(db, UserRole.STUDENT);
        var trip = BuildTrip(admin.Id, serviceDate: serviceDate);
        db.Trips.Add(trip);
        var booking = BuildBooking(trip, student.Id, BookingStatus.NO_SHOW);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return (student, trip, booking);
    }

    private static Notification BuildNotification(Guid userId) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = NotificationType.PICKUP_REMINDER,
            Title = "Nhắc giờ đón",
            Message = "Xe sẽ đón bạn sau 45 phút."
        };

    [Fact]
    public async Task Vehicles_DuplicateLicensePlate_ThrowsUniqueViolation()
    {
        await using var db = fixture.CreateDbContext();
        var plate = $"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}";
        db.Vehicles.Add(BuildVehicle(plate, StopConfiguration.VinhomesId));
        await db.SaveChangesAsync();

        db.Vehicles.Add(BuildVehicle(plate, StopConfiguration.KtxDhqgId));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
        Assert.Equal("ux_vehicles_license_plate", pgEx.ConstraintName);
    }

    [Fact]
    public async Task Vehicles_AllowsNullAssignedStopIdForBackupPool()
    {
        await using var db = fixture.CreateDbContext();
        var vehicle = BuildVehicle($"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}", assignedStopId: null);
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();

        await using var check = fixture.CreateDbContext();
        var saved = await check.Vehicles.AsNoTracking().SingleAsync(v => v.Id == vehicle.Id);
        Assert.Null(saved.AssignedStopId);
        Assert.True(saved.IsActive);
    }

    [Fact]
    public async Task Vehicles_CapacityBelowOne_ThrowsCheckViolation()
    {
        await using var db = fixture.CreateDbContext();
        var vehicle = BuildVehicle($"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}", capacity: 0);
        db.Vehicles.Add(vehicle);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
        Assert.Equal("ck_vehicles_capacity_positive", pgEx.ConstraintName);
    }

    [Theory]
    [InlineData("ck_vehicles_fuel_consumption_positive", true)]
    [InlineData("ck_vehicles_average_speed_positive", false)]
    public async Task Vehicles_NonPositiveFuelOrSpeed_ThrowsCheckViolation(string constraint, bool fuel)
    {
        await using var db = fixture.CreateDbContext();
        var vehicle = BuildVehicle($"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}");
        if (fuel)
        {
            vehicle.FuelConsumptionLitersPer100Km = 0m;
        }
        else
        {
            vehicle.AverageSpeedKmh = -1m;
        }

        db.Vehicles.Add(vehicle);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
        Assert.Equal(constraint, pgEx.ConstraintName);
    }

    [Fact]
    public async Task Trips_DraftAndOpenCollideOnSameVehicleSlotDirection_AndCancelledFreesVehicle()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var vehicle = BuildVehicle($"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}", StopConfiguration.VinhomesId);
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();

        var date = new DateOnly(2031, 3, 1);
        var draftTrip = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        draftTrip.Status = TripStatus.DRAFT;
        draftTrip.VehicleId = vehicle.Id;
        db.Trips.Add(draftTrip);
        await db.SaveChangesAsync();

        var openTrip = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        openTrip.Status = TripStatus.OPEN;
        openTrip.VehicleId = vehicle.Id;
        db.Trips.Add(openTrip);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
        Assert.Equal("ux_trips_active_slot_vehicle", pgEx.ConstraintName);

        // Detach colliding openTrip, cancel draftTrip, then openTrip with same vehicle succeeds.
        db.Entry(openTrip).State = EntityState.Detached;
        draftTrip.Status = TripStatus.CANCELLED;
        await db.SaveChangesAsync();

        var replacementTrip = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        replacementTrip.Status = TripStatus.OPEN;
        replacementTrip.VehicleId = vehicle.Id;
        db.Trips.Add(replacementTrip);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Trips_SameVehicleDifferentDirection_Allowed()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var vehicle = BuildVehicle($"51B-{Random.Shared.Next(100, 999)}.{Random.Shared.Next(10, 99)}", StopConfiguration.VinhomesId);
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();

        var date = new DateOnly(2031, 3, 2);
        var toCampus = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        toCampus.VehicleId = vehicle.Id;
        var fromCampus = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.FROM_CAMPUS);
        fromCampus.VehicleId = vehicle.Id;
        db.Trips.AddRange(toCampus, fromCampus);
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.Trips.CountAsync(t => t.VehicleId == vehicle.Id && t.ServiceDate == date));
    }

    [Fact]
    public async Task Trips_NullVehicleId_NeverCollides()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var date = new DateOnly(2031, 3, 3);

        var t1 = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        var t2 = BuildTrip(admin.Id, serviceDate: date, slotKey: "SLOT_1_MORNING", direction: TripDirection.TO_CAMPUS);
        db.Trips.AddRange(t1, t2);
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.Trips.CountAsync(t => t.ServiceDate == date && t.VehicleId == null));
    }

    [Fact]
    public async Task Trip_DraftStatus_PersistsAsString()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await CreateUserAsync(db, UserRole.ADMIN);
        var trip = BuildTrip(admin.Id, serviceDate: new DateOnly(2031, 3, 4));
        trip.Status = TripStatus.DRAFT;
        db.Trips.Add(trip);
        await db.SaveChangesAsync();

        await using var check = fixture.CreateDbContext();
        var rawStatus = await check.Database
            .SqlQuery<string>($"SELECT status AS \"Value\" FROM trips WHERE id = {trip.Id}")
            .SingleAsync();
        Assert.Equal("DRAFT", rawStatus);
    }

    [Theory]
    [InlineData(NotificationType.TRIP_VEHICLE_CHANGED)]
    [InlineData(NotificationType.STOP_INFO_UPDATED)]
    public async Task Notification_NewTypes_Persist(NotificationType type)
    {
        await using var db = fixture.CreateDbContext();
        var student = await CreateUserAsync(db, UserRole.STUDENT);
        var notif = BuildNotification(student.Id);
        notif.Type = type;
        db.Notifications.Add(notif);
        await db.SaveChangesAsync();

        await using var check = fixture.CreateDbContext();
        var saved = await check.Notifications.AsNoTracking().SingleAsync(n => n.Id == notif.Id);
        Assert.Equal(type, saved.Type);
    }

    [Fact]
    public async Task Stops_LatitudeWithoutLongitude_ThrowsCheckViolation()
    {
        await using var db = fixture.CreateDbContext();
        db.Stops.Add(new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"S-{Guid.NewGuid():N}"[..16],
            Name = "Stop Missing Lng",
            Latitude = 10.8411,
            Longitude = null
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Theory]
    [InlineData(-90.1, 106.8)]
    [InlineData(90.1, 106.8)]
    [InlineData(10.8, -180.1)]
    [InlineData(10.8, 180.1)]
    public async Task Stops_CoordinatesOutOfRange_ThrowsCheckViolation(double latitude, double longitude)
    {
        await using var db = fixture.CreateDbContext();
        db.Stops.Add(new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"S-{Guid.NewGuid():N}"[..16],
            Name = "Stop Out Of Range",
            Latitude = latitude,
            Longitude = longitude
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task Stops_NullCoordinates_Allowed()
    {
        var stopId = Guid.NewGuid();
        try
        {
            await using var db = fixture.CreateDbContext();
            var stop = new Stop
            {
                Id = stopId,
                Code = $"S-{Guid.NewGuid():N}"[..16],
                Name = "Stop Null Coords",
                Latitude = null,
                Longitude = null
            };
            db.Stops.Add(stop);
            await db.SaveChangesAsync();

            await using var check = fixture.CreateDbContext();
            var saved = await check.Stops.AsNoTracking().SingleAsync(s => s.Id == stopId);
            Assert.Null(saved.Latitude);
            Assert.Null(saved.Longitude);
        }
        finally
        {
            await using var cleanup = fixture.CreateDbContext();
            await cleanup.Stops.Where(s => s.Id == stopId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task StopRoutes_OnePerStop_DuplicateThrowsUniqueViolation()
    {
        var stopId = Guid.NewGuid();
        try
        {
            await using (var db1 = fixture.CreateDbContext())
            {
                db1.Stops.Add(new Stop
                {
                    Id = stopId,
                    Code = $"S-{Guid.NewGuid():N}"[..16],
                    Name = "Stop With Route",
                    Latitude = 10.84,
                    Longitude = 106.81
                });
                db1.StopRoutes.Add(new StopRoute
                {
                    StopId = stopId,
                    DistanceMeters = 5200,
                    DurationSeconds = 720,
                    Geometry = "{\"type\":\"LineString\",\"coordinates\":[[106.81,10.84],[106.82,10.85]]}",
                    Source = "openrouteservice"
                });
                await db1.SaveChangesAsync();
            }

            await using var db2 = fixture.CreateDbContext();
            db2.StopRoutes.Add(new StopRoute
            {
                StopId = stopId,
                DistanceMeters = 5300,
                DurationSeconds = 730,
                Geometry = "{\"type\":\"LineString\",\"coordinates\":[[106.81,10.84],[106.82,10.85]]}",
                Source = "openrouteservice"
            });

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
            var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
        }
        finally
        {
            await using var cleanup = fixture.CreateDbContext();
            await cleanup.StopRoutes.Where(sr => sr.StopId == stopId).ExecuteDeleteAsync();
            await cleanup.Stops.Where(s => s.Id == stopId).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task StopRoutes_DeleteStop_Restricted()
    {
        var stopId = Guid.NewGuid();
        try
        {
            await using (var db1 = fixture.CreateDbContext())
            {
                db1.Stops.Add(new Stop
                {
                    Id = stopId,
                    Code = $"S-{Guid.NewGuid():N}"[..16],
                    Name = "Stop Restricted Delete",
                    Latitude = 10.84,
                    Longitude = 106.81
                });
                db1.StopRoutes.Add(new StopRoute
                {
                    StopId = stopId,
                    DistanceMeters = 4800,
                    DurationSeconds = 650,
                    Geometry = "{\"type\":\"LineString\",\"coordinates\":[[106.81,10.84],[106.82,10.85]]}",
                    Source = "openrouteservice"
                });
                await db1.SaveChangesAsync();
            }

            await using var db2 = fixture.CreateDbContext();
            var stop = await db2.Stops.SingleAsync(s => s.Id == stopId);
            db2.Stops.Remove(stop);

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db2.SaveChangesAsync());
            var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
            Assert.Equal(PostgresErrorCodes.RestrictViolation, pgEx.SqlState);
        }
        finally
        {
            await using var cleanup = fixture.CreateDbContext();
            await cleanup.StopRoutes.Where(sr => sr.StopId == stopId).ExecuteDeleteAsync();
            await cleanup.Stops.Where(s => s.Id == stopId).ExecuteDeleteAsync();
        }
    }

    private static Vehicle BuildVehicle(string licensePlate, Guid? assignedStopId = null, int capacity = 45) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = $"Xe {licensePlate}",
            LicensePlate = licensePlate,
            Color = "Cam",
            Capacity = capacity,
            AssignedStopId = assignedStopId,
        };

    private static Booking BuildBooking(Trip trip, Guid studentId, BookingStatus status, int? queueSeq = null) =>
        new()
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

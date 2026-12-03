using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Infrastructure;

public static class DatabaseSeeder
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    // Đặt chỗ khóa ở T - 12h (BR-06) ⇒ chuyến mẫu "ngày mai" đã đóng từ tối nay; seed vài ngày tới (≤ 30 ngày).
    public const int SampleTripDaysAhead = 3;

    public static async Task SeedAsync(
        AppDbContext db,
        IConfiguration configuration,
        TimeProvider timeProvider,
        CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().ToUniversalTime();

        await SeedConfiguredUsersAsync(db, configuration["Seed:AdminEmails"], UserRole.ADMIN, "Admin", now, ct);
        await SeedConfiguredUsersAsync(db, configuration["Seed:CoordinatorEmails"], UserRole.COORDINATOR, "Coordinator", now, ct);
        await SeedSampleStudentAsync(db, now, ct);
        await db.SaveChangesAsync(ct);

        await SeedVehiclesAsync(db, now, ct);
        await db.SaveChangesAsync(ct);

        await SeedSampleTripsAsync(db, now, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedConfiguredUsersAsync(
        AppDbContext db,
        string? rawEmails,
        UserRole role,
        string namePrefix,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawEmails))
            return;

        var emails = rawEmails
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.ToLowerInvariant())
            .Distinct()
            .ToList();

        if (emails.Count == 0)
            return;

        var existingUsers = await db.Users
            .Where(u => emails.Contains(u.Email))
            .ToListAsync(ct);
        var existingEmails = existingUsers.Select(u => u.Email.ToLowerInvariant()).ToList();

        // Đã đăng nhập Google trước khi có cấu hình (tự tạo STUDENT) ⇒ nâng lên đúng role.
        foreach (var user in existingUsers.Where(u => u.Role != role))
            user.Role = role;

        var index = 1;
        foreach (var email in emails)
        {
            if (existingEmails.Contains(email))
            {
                index++;
                continue;
            }

            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                FullName = $"{namePrefix} {index}",
                Role = role,
                CreatedAt = now
            });
            index++;
        }
    }

    private static async Task SeedSampleStudentAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        const string sampleEmail = "student.demo@fpt.edu.vn";
        var exists = await db.Users.AnyAsync(u => u.Email == sampleEmail, ct);
        if (exists)
            return;

        db.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Email = sampleEmail,
            StudentCode = "SE180001",
            FullName = "Sinh viên mẫu",
            Role = UserRole.STUDENT,
            CreatedAt = now
        });
    }

    private static async Task SeedVehiclesAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var defaults = new[]
        {
            new Vehicle
            {
                Id = Guid.NewGuid(),
                Name = "F-Bus Vinhomes 01",
                LicensePlate = "51B-101.01",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.VinhomesId,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Vehicle
            {
                Id = Guid.NewGuid(),
                Name = "F-Bus Vinhomes 02",
                LicensePlate = "51B-101.02",
                Color = "Trắng",
                Capacity = 45,
                AssignedStopId = StopConfiguration.VinhomesId,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Vehicle
            {
                Id = Guid.NewGuid(),
                Name = "F-Bus KTX 01",
                LicensePlate = "51B-102.01",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.KtxDhqgId,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Vehicle
            {
                Id = Guid.NewGuid(),
                Name = "F-Bus KTX 02",
                LicensePlate = "51B-102.02",
                Color = "Xanh dương",
                Capacity = 45,
                AssignedStopId = StopConfiguration.KtxDhqgId,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Vehicle
            {
                Id = Guid.NewGuid(),
                Name = "F-Bus GTVT 01",
                LicensePlate = "51B-103.03",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.DhGtvtId,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Vehicle
            {
                Id = Guid.NewGuid(),
                Name = "F-Bus Dự phòng 01",
                LicensePlate = "51B-999.01",
                Color = "Bạc",
                Capacity = 45,
                AssignedStopId = null,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        var plates = defaults.Select(v => v.LicensePlate).ToList();
        var existingPlates = (await db.Vehicles
                .Where(v => plates.Contains(v.LicensePlate))
                .Select(v => v.LicensePlate)
                .ToListAsync(ct))
            .ToHashSet();

        foreach (var vehicle in defaults)
        {
            if (!existingPlates.Contains(vehicle.LicensePlate))
                db.Vehicles.Add(vehicle);
        }
    }

    private static async Task SeedSampleTripsAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var admin = await db.Users
            .Where(u => u.Role == UserRole.ADMIN)
            .OrderBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (admin is null)
            return;

        var vnNow = now.ToOffset(VietnamOffset);
        var serviceDate = DateOnly.FromDateTime(vnNow.DateTime.AddDays(SampleTripDaysAhead));

        if (await db.Trips.AnyAsync(t => t.ServiceDate == serviceDate, ct))
            return;

        var vehiclesByPlate = await db.Vehicles
            .Where(v => v.LicensePlate == "51B-101.01" || v.LicensePlate == "51B-102.02" || v.LicensePlate == "51B-103.03")
            .ToDictionaryAsync(v => v.LicensePlate, ct);

        var dateTag = serviceDate.ToString("yyyyMMdd");
        var morningDeparture = new DateTimeOffset(serviceDate.ToDateTime(new TimeOnly(6, 30)), VietnamOffset).ToUniversalTime();
        var afternoonDeparture = new DateTimeOffset(serviceDate.ToDateTime(new TimeOnly(17, 30)), VietnamOffset).ToUniversalTime();

        db.Trips.AddRange(
            new Trip
            {
                Id = Guid.NewGuid(),
                TripCode = $"FB-{dateTag}-M1-01",
                ServiceDate = serviceDate,
                SlotKey = "SLOT_1_MORNING",
                Direction = TripDirection.TO_CAMPUS,
                OriginStopId = StopConfiguration.VinhomesId,
                DestinationStopId = StopConfiguration.FptuHcmId,
                DepartureTime = morningDeparture,
                Capacity = 45,
                AvailableSeats = 45,
                VehicleId = vehiclesByPlate.GetValueOrDefault("51B-101.01")?.Id,
                VehicleLabel = "51B-101.01",
                Status = TripStatus.OPEN,
                CreatedBy = admin.Id,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Trip
            {
                Id = Guid.NewGuid(),
                TripCode = $"FB-{dateTag}-M1-02",
                ServiceDate = serviceDate,
                SlotKey = "SLOT_1_MORNING",
                Direction = TripDirection.TO_CAMPUS,
                OriginStopId = StopConfiguration.KtxDhqgId,
                DestinationStopId = StopConfiguration.FptuHcmId,
                DepartureTime = morningDeparture,
                Capacity = 45,
                AvailableSeats = 45,
                VehicleId = vehiclesByPlate.GetValueOrDefault("51B-102.02")?.Id,
                VehicleLabel = "51B-102.02",
                Status = TripStatus.OPEN,
                CreatedBy = admin.Id,
                CreatedAt = now,
                UpdatedAt = now
            },
            new Trip
            {
                Id = Guid.NewGuid(),
                TripCode = $"FB-{dateTag}-A4-01",
                ServiceDate = serviceDate,
                SlotKey = "SLOT_4_EVENING",
                Direction = TripDirection.FROM_CAMPUS,
                OriginStopId = StopConfiguration.FptuHcmId,
                DestinationStopId = StopConfiguration.DhGtvtId,
                DepartureTime = afternoonDeparture,
                Capacity = 45,
                AvailableSeats = 45,
                VehicleId = vehiclesByPlate.GetValueOrDefault("51B-103.03")?.Id,
                VehicleLabel = "51B-103.03",
                Status = TripStatus.OPEN,
                CreatedBy = admin.Id,
                CreatedAt = now,
                UpdatedAt = now
            });
    }
}

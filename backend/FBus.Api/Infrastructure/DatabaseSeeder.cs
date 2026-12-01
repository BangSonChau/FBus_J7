using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Infrastructure;

public static class DatabaseSeeder
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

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

        await SeedSampleTripsForTomorrowAsync(db, now, ct);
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

        var existingEmails = await db.Users
            .Where(u => emails.Contains(u.Email.ToLower()))
            .Select(u => u.Email.ToLower())
            .ToListAsync(ct);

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

    private static async Task SeedSampleTripsForTomorrowAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var admin = await db.Users
            .Where(u => u.Role == UserRole.ADMIN)
            .OrderBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (admin is null)
            return;

        var vnNow = now.ToOffset(VietnamOffset);
        var tomorrow = DateOnly.FromDateTime(vnNow.DateTime.AddDays(1));

        var hasTripsForTomorrow = await db.Trips.AnyAsync(t => t.ServiceDate == tomorrow, ct);
        if (hasTripsForTomorrow)
            return;

        var dateTag = tomorrow.ToString("yyyyMMdd");
        var morningDeparture = new DateTimeOffset(tomorrow.ToDateTime(new TimeOnly(6, 30)), VietnamOffset).ToUniversalTime();
        var afternoonDeparture = new DateTimeOffset(tomorrow.ToDateTime(new TimeOnly(17, 30)), VietnamOffset).ToUniversalTime();

        db.Trips.AddRange(
            new Trip
            {
                Id = Guid.NewGuid(),
                TripCode = $"FB-{dateTag}-M1-01",
                ServiceDate = tomorrow,
                SlotKey = "SLOT_1_MORNING",
                Direction = TripDirection.TO_CAMPUS,
                OriginStopId = StopConfiguration.VinhomesId,
                DestinationStopId = StopConfiguration.FptuHcmId,
                DepartureTime = morningDeparture,
                Capacity = 45,
                AvailableSeats = 45,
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
                ServiceDate = tomorrow,
                SlotKey = "SLOT_1_MORNING",
                Direction = TripDirection.TO_CAMPUS,
                OriginStopId = StopConfiguration.KtxDhqgId,
                DestinationStopId = StopConfiguration.FptuHcmId,
                DepartureTime = morningDeparture,
                Capacity = 45,
                AvailableSeats = 45,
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
                ServiceDate = tomorrow,
                SlotKey = "SLOT_4_EVENING",
                Direction = TripDirection.FROM_CAMPUS,
                OriginStopId = StopConfiguration.FptuHcmId,
                DestinationStopId = StopConfiguration.DhGtvtId,
                DepartureTime = afternoonDeparture,
                Capacity = 45,
                AvailableSeats = 45,
                VehicleLabel = "51B-103.03",
                Status = TripStatus.OPEN,
                CreatedBy = admin.Id,
                CreatedAt = now,
                UpdatedAt = now
            });
    }
}

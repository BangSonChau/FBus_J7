using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;

namespace FBus.Tests.Features.Trips;

/// <summary>Seed + HTTP helper dùng chung cho các test sửa chuyến (đổi giờ/sức chứa, đổi xe).</summary>
internal static class TripTestSupport
{
    public static readonly TimeSpan Vn = TimeSpan.FromHours(7);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task<User> SeedUserAsync(PostgresFixture pg, UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"edit.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = pg.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Vehicle> SeedVehicleAsync(
        PostgresFixture pg,
        int capacity = 45,
        bool isActive = true,
        Guid? assignedStopId = null,
        bool backup = false,
        decimal? averageSpeedKmh = null)
    {
        var id = Guid.NewGuid();
        var vehicle = new Vehicle
        {
            Id = id,
            Name = $"Xe test {id.ToString("N")[..6]}",
            LicensePlate = $"51T-{id.ToString("N")[..8].ToUpperInvariant()}",
            Color = "Cam",
            Capacity = capacity,
            AssignedStopId = backup ? null : assignedStopId ?? StopConfiguration.KtxDhqgId,
            IsActive = isActive,
            AverageSpeedKmh = averageSpeedKmh,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = pg.CreateDbContext();
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();
        return vehicle;
    }

    /// <summary>Chuyến TO_CAMPUS từ KTX_DHQG, SLOT_1_MORNING (khung 05:30–06:30); <c>vehicle = null</c> mô phỏng chuyến cũ chưa gắn xe.</summary>
    public static async Task<Trip> SeedTripAsync(
        PostgresFixture pg,
        Guid creatorId,
        DateTimeOffset departureLocal,
        TripStatus status = TripStatus.OPEN,
        int capacity = 40,
        int availableSeats = 40,
        Vehicle? vehicle = null,
        DateTimeOffset? reminderSentAt = null)
    {
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{departureLocal:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            ServiceDate = DateOnly.FromDateTime(departureLocal.DateTime),
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.KtxDhqgId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departureLocal.ToUniversalTime(),
            Capacity = capacity,
            AvailableSeats = availableSeats,
            NextQueueSeq = 100,
            VehicleId = vehicle?.Id,
            VehicleLabel = vehicle is null ? null : $"{vehicle.Name} ({vehicle.LicensePlate})",
            Status = status,
            ReminderSentAt = reminderSentAt,
            CreatedBy = creatorId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = pg.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    public static async Task<Booking> SeedBookingAsync(
        PostgresFixture pg,
        Trip trip,
        Guid studentId,
        BookingStatus status,
        int? queueSeq = null)
    {
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = status,
            QueueSeq = queueSeq,
            CancelledAt = status == BookingStatus.CANCELLED ? DateTimeOffset.UtcNow : null,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = pg.CreateDbContext();
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    public static async Task<HttpClient> LoginAsync(TripsWebApplicationFactory factory, User user)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(user.Email));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(Json);
        Assert.NotNull(body);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.Data.AccessToken);
        return client;
    }

    public static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal(code, root.GetProperty("error").GetProperty("code").GetString());
    }
}

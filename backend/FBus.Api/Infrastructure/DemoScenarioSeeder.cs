using System.Text.Json;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Infrastructure;

/// <summary>
/// Dữ liệu demo cho bản đồ và gợi ý đổi xe (BR-28, BR-29, BR-30): bật bằng <c>Seed:DemoScenario=true</c>, chỉ ở Development.
/// Không cần khóa OpenRouteService: tuyến của trạm được seed sẵn nếu trạm chưa có tuyến. Chạy lại không nhân đôi dữ liệu.
/// </summary>
public static class DemoScenarioSeeder
{
    public const string ConfigKey = "Seed:DemoScenario";
    public const string RouteSource = "DEMO_SEED";
    public const string TripCodePrefix = "DEMO-";
    public const string AdminEmail = "admin@fbus.local";
    public const string CoordinatorEmail = "coordinator@fbus.local";
    // Ngày demo = hôm nay + 2 (giờ VN): còn xa mốc khóa T − 12h nên hàng chờ còn hiệu lực.
    public const int DaysAhead = 2;
    public const int StudentCount = 32;

    // Xe dự phòng (dùng được ở mọi trạm), khai đủ tiêu hao + vận tốc để tham gia gợi ý.
    public const string BigPlate = "51B-900.45";
    public const string SmallPlate = "51B-900.16";
    public const string MiniAPlate = "51B-900.21";
    public const string MiniBPlate = "51B-900.22";
    public const string MiniCPlate = "51B-900.23";
    // Xe chỉ thuộc trạm KTX: rẻ xăng nhưng vận tốc thấp ⇒ giờ đến lệch nhiều so với thời gian tuyến.
    public const string SlowKtxPlate = "51B-900.12";

    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static string StudentEmail(int index) => $"demo.sv{index:00}@fpt.edu.vn";

    public static DateOnly ServiceDateFor(DateTimeOffset now) =>
        DateOnly.FromDateTime(now.ToOffset(VietnamOffset).DateTime).AddDays(DaysAhead);

    public static async Task SeedAsync(
        AppDbContext db,
        IConfiguration configuration,
        bool isDevelopment,
        TimeProvider timeProvider,
        CancellationToken ct = default)
    {
        if (!isDevelopment || !configuration.GetValue<bool>(ConfigKey))
            return;

        var now = timeProvider.GetUtcNow().ToUniversalTime();

        var admin = await EnsureUserAsync(db, AdminEmail, "Admin Demo", UserRole.ADMIN, null, now, ct);
        await EnsureUserAsync(db, CoordinatorEmail, "Điều phối Demo", UserRole.COORDINATOR, null, now, ct);
        var students = new List<User>();
        for (var i = 1; i <= StudentCount; i++)
            students.Add(await EnsureUserAsync(db, StudentEmail(i), $"Sinh viên Demo {i:00}", UserRole.STUDENT, $"DM9900{i:00}", now, ct));

        await SeedStopCoordinatesAndRoutesAsync(db, now, ct);
        var vehicles = await EnsureVehiclesAsync(db, now, ct);
        await db.SaveChangesAsync(ct);

        await SeedTripsAsync(db, admin, students, vehicles, ServiceDateFor(now), now, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task<User> EnsureUserAsync(
        AppDbContext db, string email, string fullName, UserRole role, string? studentCode, DateTimeOffset now, CancellationToken ct)
    {
        var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (existing is not null)
            return existing;

        var user = new User { Id = Guid.NewGuid(), Email = email, FullName = fullName, Role = role, StudentCode = studentCode, CreatedAt = now };
        db.Users.Add(user);
        return user;
    }

    private static async Task SeedStopCoordinatesAndRoutesAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        // (lat, lon) gần đúng; chỉ điền khi trạm chưa có tọa độ để không ghi đè dữ liệu Admin đã nhập.
        var campus = (Lat: 10.8411, Lon: 106.8098);
        var coordinates = new Dictionary<Guid, (double Lat, double Lon)>
        {
            [StopConfiguration.FptuHcmId] = campus,
            [StopConfiguration.VinhomesId] = (10.8430, 106.8380),
            [StopConfiguration.KtxDhqgId] = (10.8822, 106.7826),
            [StopConfiguration.DhGtvtId] = (10.8456, 106.7942),
        };
        // Quãng đường / thời gian gần đúng tới trường.
        var routes = new Dictionary<Guid, (int Meters, int Seconds)>
        {
            [StopConfiguration.VinhomesId] = (4500, 720),
            [StopConfiguration.KtxDhqgId] = (9000, 1320),
            [StopConfiguration.DhGtvtId] = (3500, 600),
        };

        var stops = await db.Stops.Where(s => coordinates.Keys.Contains(s.Id)).ToListAsync(ct);
        foreach (var stop in stops.Where(s => s.Latitude is null || s.Longitude is null))
            (stop.Latitude, stop.Longitude) = coordinates[stop.Id];

        var routed = await db.StopRoutes.Select(r => r.StopId).ToListAsync(ct);
        foreach (var (stopId, (meters, seconds)) in routes.Where(r => !routed.Contains(r.Key)))
        {
            var from = coordinates[stopId];
            var mid = ((from.Lat + campus.Lat) / 2, (from.Lon + campus.Lon) / 2);
            db.StopRoutes.Add(new StopRoute
            {
                StopId = stopId,
                DistanceMeters = meters,
                DurationSeconds = seconds,
                // [[lon, lat], ...] như RoutingService lưu.
                Geometry = JsonSerializer.Serialize(new[]
                {
                    new[] { from.Lon, from.Lat },
                    new[] { mid.Item2, mid.Item1 },
                    new[] { campus.Lon, campus.Lat },
                }),
                Source = RouteSource,
                ComputedAt = now,
            });
        }
    }

    private static async Task<Dictionary<string, Vehicle>> EnsureVehiclesAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        Vehicle Spec(string plate, string name, int capacity, decimal fuel, decimal speed, Guid? stopId = null) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            LicensePlate = plate,
            Color = "Cam",
            Capacity = capacity,
            AssignedStopId = stopId,
            IsActive = true,
            FuelConsumptionLitersPer100Km = fuel,
            AverageSpeedKmh = speed,
            CreatedAt = now,
            UpdatedAt = now,
        };

        var specs = new[]
        {
            Spec(BigPlate, "Demo Xe lớn 45 chỗ", 45, 28m, 40m),
            Spec(SmallPlate, "Demo Xe nhỏ 16 chỗ", 16, 12m, 40m),
            Spec(MiniAPlate, "Demo Xe mini A", 2, 8m, 40m),
            Spec(MiniBPlate, "Demo Xe mini B", 2, 8m, 40m),
            Spec(MiniCPlate, "Demo Xe mini C", 2, 8m, 40m),
            Spec(SlowKtxPlate, "Demo Xe điện chậm KTX", 20, 6m, 12m, StopConfiguration.KtxDhqgId),
        };

        var plates = specs.Select(v => v.LicensePlate).ToList();
        var result = await db.Vehicles.Where(v => plates.Contains(v.LicensePlate)).ToDictionaryAsync(v => v.LicensePlate, ct);
        foreach (var spec in specs.Where(s => !result.ContainsKey(s.LicensePlate)))
        {
            db.Vehicles.Add(spec);
            result[spec.LicensePlate] = spec;
        }

        return result;
    }

    private static async Task SeedTripsAsync(
        AppDbContext db,
        User admin,
        IReadOnlyList<User> students,
        IReadOnlyDictionary<string, Vehicle> vehicles,
        DateOnly serviceDate,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var dateTag = serviceDate.ToString("yyyyMMdd");
        if (await db.Trips.AnyAsync(t => t.TripCode.StartsWith(TripCodePrefix + dateTag), ct))
            return;

        void AddTrip(string code, string slotKey, TripDirection direction, Guid externalStopId, TimeOnly departure,
            string plate, int capacity, int confirmed, int waitlisted)
        {
            var vehicle = vehicles[plate];
            var trip = new Trip
            {
                Id = Guid.NewGuid(),
                TripCode = $"{TripCodePrefix}{dateTag}-{code}",
                ServiceDate = serviceDate,
                SlotKey = slotKey,
                Direction = direction,
                OriginStopId = direction == TripDirection.TO_CAMPUS ? externalStopId : StopConfiguration.FptuHcmId,
                DestinationStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.FptuHcmId : externalStopId,
                DepartureTime = new DateTimeOffset(serviceDate.ToDateTime(departure), VietnamOffset).ToUniversalTime(),
                Capacity = capacity,
                AvailableSeats = capacity - confirmed,
                VehicleId = vehicle.Id,
                VehicleLabel = $"{vehicle.Name} ({vehicle.LicensePlate})",
                Status = TripStatus.OPEN,
                NextQueueSeq = waitlisted + 1,
                CreatedBy = admin.Id,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Trips.Add(trip);

            // Mỗi nhóm (ngày, ca, chiều) dùng sinh viên khác nhau ⇒ không vi phạm "1 vé hoạt động / slot" (BR-09).
            for (var i = 0; i < confirmed + waitlisted; i++)
            {
                var isWaiting = i >= confirmed;
                db.Bookings.Add(new Booking
                {
                    Id = Guid.NewGuid(),
                    TripId = trip.Id,
                    StudentId = students[NextStudent(slotKey, direction)].Id,
                    ServiceDate = serviceDate,
                    SlotKey = slotKey,
                    Direction = direction,
                    Status = isWaiting ? BookingStatus.WAITLISTED : BookingStatus.CONFIRMED,
                    QueueSeq = isWaiting ? i - confirmed + 1 : null,
                    CreatedAt = now.AddSeconds(i),
                    UpdatedAt = now.AddSeconds(i),
                });
            }
        }

        var cursors = new Dictionary<(string, TripDirection), int>();
        int NextStudent(string slotKey, TripDirection direction)
        {
            var next = cursors.GetValueOrDefault((slotKey, direction));
            cursors[(slotKey, direction)] = next + 1;
            return next;
        }

        // 1) Flow 8 — Cứu hàng chờ: xe mini 2 chỗ đầy, 1 người chờ ⇒ gợi ý Xe nhỏ (cứu bằng Xe lớn nhưng rẻ xăng hơn).
        AddTrip("R", "SLOT_1_MORNING", TripDirection.TO_CAMPUS, StopConfiguration.VinhomesId, new TimeOnly(6, 0), MiniAPlate, 2, 2, 1);
        // 2) Flow 8 — Tiết kiệm xăng: Xe lớn chở 2 vé ⇒ gợi ý Xe nhỏ (vẫn chừa chỗ cho người đặt thêm).
        AddTrip("F", "SLOT_2_MORNING", TripDirection.TO_CAMPUS, StopConfiguration.VinhomesId, new TimeOnly(8, 30), BigPlate, 10, 2, 0);
        // 3) ETA lệch: chuyến KTX có hàng chờ, xe rẻ nhất cứu được là xe điện chậm (12 km/h) ⇒ giờ đến lệch ~23 phút so với tuyến.
        AddTrip("ETA", "SLOT_3_AFTERNOON", TripDirection.TO_CAMPUS, StopConfiguration.KtxDhqgId, new TimeOnly(11, 30), MiniBPlate, 2, 2, 2);
        // 4) Tranh xe: X (2 người chờ) và Y (1 người chờ) cùng nhóm, Xe lớn đã bận ở Z ⇒ chỉ còn Xe nhỏ: X được cứu, Y không.
        AddTrip("X", "SLOT_4_EVENING", TripDirection.FROM_CAMPUS, StopConfiguration.DhGtvtId, new TimeOnly(17, 45), MiniBPlate, 2, 2, 2);
        AddTrip("Y", "SLOT_4_EVENING", TripDirection.FROM_CAMPUS, StopConfiguration.VinhomesId, new TimeOnly(17, 45), MiniCPlate, 2, 2, 1);
        AddTrip("Z", "SLOT_4_EVENING", TripDirection.FROM_CAMPUS, StopConfiguration.VinhomesId, new TimeOnly(17, 45), BigPlate, 45, 14, 0);
        // 5) Thiếu xe: Xe nhỏ đầy + 2 người chờ, Xe lớn bận ở V, chỉ còn xe mini ⇒ không xe nào cứu được.
        AddTrip("W", "SLOT_1_MORNING", TripDirection.FROM_CAMPUS, StopConfiguration.DhGtvtId, new TimeOnly(9, 45), SmallPlate, 16, 16, 2);
        AddTrip("V", "SLOT_1_MORNING", TripDirection.FROM_CAMPUS, StopConfiguration.VinhomesId, new TimeOnly(9, 45), BigPlate, 45, 14, 0);
    }
}

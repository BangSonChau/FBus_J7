using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Features.Vehicles.Options;
using FBus.Api.Features.Vehicles.Repositories;
using FBus.Api.Features.Vehicles.Services;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Infrastructure;

/// <summary>
/// Seed dữ liệu demo (#176). Xe demo có đủ thông số nên tham gia gợi ý đổi xe của mọi test dùng chung DB
/// ⇒ mỗi test dọn sạch dữ liệu demo và trả tọa độ trạm về như cũ.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class DemoScenarioSeederTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2041, 3, 1, 10, 0, 0, TimeSpan.FromHours(7));
    private static readonly string[] DemoPlates =
    [
        DemoScenarioSeeder.BigPlate, DemoScenarioSeeder.SmallPlate, DemoScenarioSeeder.MiniAPlate,
        DemoScenarioSeeder.MiniBPlate, DemoScenarioSeeder.MiniCPlate, DemoScenarioSeeder.SlowKtxPlate,
    ];

    private readonly PostgresFixture _postgres = postgres;
    private readonly FakeTimeProvider _time = new(Now);
    private Dictionary<Guid, (double? Lat, double? Lon)> _originalCoordinates = [];
    private List<string> _preexistingEmails = [];

    private static DateOnly ServiceDate => DemoScenarioSeeder.ServiceDateFor(Now);

    private static string[] DemoEmails =>
        [DemoScenarioSeeder.AdminEmail, DemoScenarioSeeder.CoordinatorEmail,
         .. Enumerable.Range(1, DemoScenarioSeeder.StudentCount).Select(DemoScenarioSeeder.StudentEmail)];

    public async Task InitializeAsync()
    {
        await using var db = _postgres.CreateDbContext();
        _originalCoordinates = await db.Stops.ToDictionaryAsync(s => s.Id, s => (s.Latitude, s.Longitude));
        var emails = DemoEmails;
        _preexistingEmails = await db.Users.Where(u => emails.Contains(u.Email)).Select(u => u.Email).ToListAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = _postgres.CreateDbContext();
        var prefix = DemoScenarioSeeder.TripCodePrefix;
        await db.Bookings.Where(b => b.Trip.TripCode.StartsWith(prefix)).ExecuteDeleteAsync();
        await db.Trips.Where(t => t.TripCode.StartsWith(prefix)).ExecuteDeleteAsync();
        await db.Vehicles.Where(v => DemoPlates.Contains(v.LicensePlate)).ExecuteDeleteAsync();
        await db.StopRoutes.Where(r => r.Source == DemoScenarioSeeder.RouteSource).ExecuteDeleteAsync();
        var created = DemoEmails.Except(_preexistingEmails).ToList();
        await db.Users.Where(u => created.Contains(u.Email)).ExecuteDeleteAsync();
        foreach (var stop in await db.Stops.Where(s => _originalCoordinates.Keys.Contains(s.Id)).ToListAsync())
            (stop.Latitude, stop.Longitude) = _originalCoordinates[stop.Id];
        await db.SaveChangesAsync();
    }

    private static IConfiguration Config(bool enabled) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { [DemoScenarioSeeder.ConfigKey] = enabled ? "true" : "false" })
        .Build();

    private async Task SeedAsync(bool enabled, bool isDevelopment)
    {
        await using var db = _postgres.CreateDbContext();
        await DemoScenarioSeeder.SeedAsync(db, Config(enabled), isDevelopment, _time);
    }

    private async Task<int> DemoTripCountAsync()
    {
        await using var db = _postgres.CreateDbContext();
        return await db.Trips.CountAsync(t => t.TripCode.StartsWith(DemoScenarioSeeder.TripCodePrefix));
    }

    [Fact]
    public async Task Seed_OutsideDevelopment_DoesNothing()
    {
        await SeedAsync(enabled: true, isDevelopment: false);

        Assert.Equal(0, await DemoTripCountAsync());
        await using var db = _postgres.CreateDbContext();
        Assert.False(await db.Vehicles.AnyAsync(v => DemoPlates.Contains(v.LicensePlate)));
    }

    [Fact]
    public async Task Seed_FlagOff_DoesNothing()
    {
        await SeedAsync(enabled: false, isDevelopment: true);

        Assert.Equal(0, await DemoTripCountAsync());
    }

    [Fact]
    public async Task Seed_RunTwice_IsIdempotent_AndCountsAreConsistent()
    {
        await SeedAsync(enabled: true, isDevelopment: true);
        await SeedAsync(enabled: true, isDevelopment: true);

        await using var db = _postgres.CreateDbContext();
        var trips = await db.Trips.Where(t => t.TripCode.StartsWith(DemoScenarioSeeder.TripCodePrefix)).ToListAsync();
        Assert.Equal(8, trips.Count);
        Assert.All(trips, t => Assert.Equal(ServiceDate, t.ServiceDate));
        Assert.Equal(6, await db.Vehicles.CountAsync(v => DemoPlates.Contains(v.LicensePlate)));
        Assert.Equal(DemoScenarioSeeder.StudentCount, await db.Users.CountAsync(u => u.Email.StartsWith("demo.sv")));

        var tripIds = trips.Select(t => t.Id).ToList();
        var bookings = await db.Bookings.Where(b => tripIds.Contains(b.TripId)).ToListAsync();
        foreach (var trip in trips)
        {
            var confirmed = bookings.Count(b => b.TripId == trip.Id && b.Status == BookingStatus.CONFIRMED);
            var waiting = bookings.Where(b => b.TripId == trip.Id && b.Status == BookingStatus.WAITLISTED).ToList();
            Assert.Equal(trip.Capacity - trip.AvailableSeats, confirmed);
            Assert.Equal(Enumerable.Range(1, waiting.Count), waiting.Select(b => b.QueueSeq!.Value).Order());
            Assert.Equal(waiting.Count + 1, trip.NextQueueSeq);
        }

        // Bản đồ chạy được không cần khóa ORS: mọi trạm ngoài trường có tuyến và có tọa độ.
        var external = new[] { StopConfiguration.VinhomesId, StopConfiguration.KtxDhqgId, StopConfiguration.DhGtvtId };
        Assert.Equal(3, await db.StopRoutes.CountAsync(r => external.Contains(r.StopId)));
        Assert.True(await db.Stops.Where(s => external.Contains(s.Id)).AllAsync(s => s.Latitude != null && s.Longitude != null));
    }

    [Fact]
    public async Task Seed_ExistingCoordinates_AreNotOverwritten()
    {
        await using (var setup = _postgres.CreateDbContext())
        {
            var stop = await setup.Stops.SingleAsync(s => s.Id == StopConfiguration.VinhomesId);
            stop.Latitude = 10.5;
            stop.Longitude = 106.5;
            await setup.SaveChangesAsync();
        }

        await SeedAsync(enabled: true, isDevelopment: true);

        await using var db = _postgres.CreateDbContext();
        var vinhomes = await db.Stops.SingleAsync(s => s.Id == StopConfiguration.VinhomesId);
        Assert.Equal(10.5, vinhomes.Latitude);
        Assert.Equal(106.5, vinhomes.Longitude);
    }

    [Fact]
    public async Task Seed_ProducesExpectedVehicleSuggestions()
    {
        await SeedAsync(enabled: true, isDevelopment: true);

        await using var db = _postgres.CreateDbContext();
        var service = new VehicleSuggestionService(new VehicleRepository(db), Options.Create(new FleetOptions()), _time);
        var suggestions = (await service.GetSuggestionsAsync(ServiceDate))
            .Where(s => s.TripCode.StartsWith(DemoScenarioSeeder.TripCodePrefix))
            .ToDictionary(s => s.TripCode[(s.TripCode.LastIndexOf('-') + 1)..]);

        // Flow 8: cứu hàng chờ chọn Xe nhỏ (rẻ hơn Xe lớn), tiết kiệm xăng đổi Xe lớn → Xe nhỏ.
        Assert.Equal(VehicleSuggestionKind.WAITLIST_RESCUE, suggestions["R"].Kind);
        Assert.Equal(DemoScenarioSeeder.SmallPlate, suggestions["R"].SuggestedVehicle?.LicensePlate);
        Assert.Equal(VehicleSuggestionKind.FUEL_SAVING, suggestions["F"].Kind);
        Assert.Equal(DemoScenarioSeeder.SmallPlate, suggestions["F"].SuggestedVehicle?.LicensePlate);
        // ETA lệch: xe được chọn là xe điện chậm.
        Assert.Equal(DemoScenarioSeeder.SlowKtxPlate, suggestions["ETA"].SuggestedVehicle?.LicensePlate);
        // Tranh xe: Xe nhỏ chỉ cứu X (nhiều người chờ hơn); Y trả về NO_SOLUTION.
        Assert.Equal(DemoScenarioSeeder.SmallPlate, suggestions["X"].SuggestedVehicle?.LicensePlate);
        Assert.Equal(VehicleSuggestionKind.NO_SOLUTION, suggestions["Y"].Kind);
        Assert.Null(suggestions["Y"].SuggestedVehicle);
        // Thiếu xe: không xe nào cứu được W ⇒ NO_SOLUTION.
        Assert.Equal(VehicleSuggestionKind.NO_SOLUTION, suggestions["W"].Kind);
        Assert.Null(suggestions["W"].SuggestedVehicle);
        Assert.False(suggestions.ContainsKey("Z"));
        Assert.False(suggestions.ContainsKey("V"));
    }
}

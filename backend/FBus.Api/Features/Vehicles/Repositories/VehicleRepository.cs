using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Vehicles.Repositories;

public sealed record VehicleTripGuardStats(
    int ActiveTripCount,
    bool HasLockedOrBoardingTrips,
    int MaxBookedSeats,
    int MaxDraftCapacity);

/// <summary>Dữ liệu một ngày cho bộ gợi ý đổi xe (BR-29): chuyến chưa hủy, hàng chờ, quãng đường tuyến và xe có đủ thông số.</summary>
public sealed record StopRouteMetrics(int DistanceMeters, int DurationSeconds);

public sealed record TripBookingSuggestionStats(
    int ConfirmedCount,
    int WaitlistedCount,
    IReadOnlyList<DateTimeOffset?> WaitlistBannedUntils);

public sealed record VehicleSuggestionData(
    IReadOnlyList<Trip> Trips,
    IReadOnlyDictionary<Guid, TripBookingSuggestionStats> BookingStatsByTrip,
    IReadOnlyDictionary<Guid, StopRouteMetrics> RoutesByStop,
    IReadOnlyList<Vehicle> CandidateVehicles);

public sealed class VehicleRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<IReadOnlyList<VehicleResponse>> GetVehiclesAsync(
        Guid? stopId,
        bool includeBackup,
        bool onlyActive,
        DateOnly? serviceDate,
        string? slotKey,
        TripDirection? direction,
        CancellationToken ct = default)
    {
        var query = _db.Vehicles.AsNoTracking();

        if (onlyActive)
        {
            query = query.Where(v => v.IsActive);
        }

        if (stopId.HasValue)
        {
            query = includeBackup
                ? query.Where(v => v.AssignedStopId == stopId.Value || v.AssignedStopId == null)
                : query.Where(v => v.AssignedStopId == stopId.Value);
        }

        if (serviceDate.HasValue && !string.IsNullOrEmpty(slotKey) && direction.HasValue)
        {
            var busyVehicleIds = _db.Trips
                .AsNoTracking()
                .Where(t => t.ServiceDate == serviceDate.Value
                            && t.SlotKey == slotKey
                            && t.Direction == direction.Value
                            && t.Status != TripStatus.CANCELLED
                            && t.VehicleId != null)
                .Select(t => t.VehicleId!.Value);

            query = query.Where(v => !busyVehicleIds.Contains(v.Id));
        }

        return await query
            .OrderBy(v => v.AssignedStopId == null)
            .ThenBy(v => v.Name)
            .ThenBy(v => v.LicensePlate)
            .Select(v => new VehicleResponse(
                v.Id,
                v.Name,
                v.LicensePlate,
                v.Color,
                v.Capacity,
                v.AssignedStop != null
                    ? new VehicleStopDto(v.AssignedStop.Id, v.AssignedStop.Code, v.AssignedStop.Name)
                    : null,
                v.AssignedStopId == null,
                v.IsActive,
                v.FuelConsumptionLitersPer100Km,
                v.AverageSpeedKmh,
                v.Trips.Count(t => t.Status == TripStatus.DRAFT
                                   || t.Status == TripStatus.OPEN
                                   || t.Status == TripStatus.LOCKED
                                   || t.Status == TripStatus.BOARDING),
                v.CreatedAt,
                v.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<VehicleSuggestionData> GetSuggestionDataAsync(DateOnly serviceDate, CancellationToken ct = default)
    {
        var trips = await _db.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle)
            .Where(t => t.ServiceDate == serviceDate && t.Status != TripStatus.CANCELLED)
            .ToListAsync(ct);

        var tripIds = trips.Select(t => t.Id).ToList();
        var bookingStats = await _db.Bookings
            .AsNoTracking()
            .Where(b => tripIds.Contains(b.TripId)
                        && (b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.WAITLISTED))
            .Select(b => new
            {
                b.TripId,
                b.Status,
                b.Student.BookingBannedUntil,
            })
            .ToListAsync(ct);

        var statsByTrip = bookingStats
            .GroupBy(b => b.TripId)
            .ToDictionary(
                g => g.Key,
                g => new TripBookingSuggestionStats(
                    g.Count(x => x.Status == BookingStatus.CONFIRMED),
                    g.Count(x => x.Status == BookingStatus.WAITLISTED),
                    g.Where(x => x.Status == BookingStatus.WAITLISTED)
                        .Select(x => x.BookingBannedUntil)
                        .ToList()));

        var externalStopIds = trips
            .Select(t => t.Direction == TripDirection.TO_CAMPUS ? t.OriginStopId : t.DestinationStopId)
            .Distinct()
            .ToList();
        var routes = await _db.StopRoutes
            .AsNoTracking()
            .Where(r => externalStopIds.Contains(r.StopId))
            .ToDictionaryAsync(r => r.StopId, r => new StopRouteMetrics(r.DistanceMeters, r.DurationSeconds), ct);

        var vehicles = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.IsActive && v.FuelConsumptionLitersPer100Km != null && v.AverageSpeedKmh != null)
            .ToListAsync(ct);

        return new VehicleSuggestionData(trips, statsByTrip, routes, vehicles);
    }

    public Task<Vehicle?> FindByIdForUpdateAsync(Guid vehicleId, CancellationToken ct = default) =>
        _db.Vehicles
            .Include(v => v.AssignedStop)
            .FirstOrDefaultAsync(v => v.Id == vehicleId, ct);

    public Task<Stop?> FindStopByIdAsync(Guid stopId, CancellationToken ct = default) =>
        _db.Stops
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == stopId, ct);

    public Task<bool> ExistsByLicensePlateAsync(
        string normalizedLicensePlate,
        Guid? excludeVehicleId = null,
        CancellationToken ct = default) =>
        _db.Vehicles.AnyAsync(
            v => v.LicensePlate == normalizedLicensePlate
                 && (!excludeVehicleId.HasValue || v.Id != excludeVehicleId.Value),
            ct);

    public async Task<VehicleTripGuardStats> GetTripGuardStatsAsync(Guid vehicleId, CancellationToken ct = default)
    {
        var trips = await _db.Trips
            .AsNoTracking()
            .Where(t => t.VehicleId == vehicleId
                        && (t.Status == TripStatus.DRAFT
                            || t.Status == TripStatus.OPEN
                            || t.Status == TripStatus.LOCKED
                            || t.Status == TripStatus.BOARDING))
            .Select(t => new
            {
                t.Status,
                t.Capacity,
                BookedSeats = t.Capacity - t.AvailableSeats,
            })
            .ToListAsync(ct);

        if (trips.Count == 0)
        {
            return new VehicleTripGuardStats(0, false, 0, 0);
        }

        var hasLockedOrBoarding = trips.Any(t => t.Status is TripStatus.LOCKED or TripStatus.BOARDING);
        var maxBookedSeats = trips
            .Where(t => t.Status is TripStatus.OPEN or TripStatus.LOCKED or TripStatus.BOARDING)
            .Select(t => t.BookedSeats)
            .DefaultIfEmpty(0)
            .Max();
        var maxDraftCapacity = trips
            .Where(t => t.Status == TripStatus.DRAFT)
            .Select(t => t.Capacity)
            .DefaultIfEmpty(0)
            .Max();

        return new VehicleTripGuardStats(trips.Count, hasLockedOrBoarding, maxBookedSeats, maxDraftCapacity);
    }

    public void Add(Vehicle vehicle) => _db.Vehicles.Add(vehicle);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

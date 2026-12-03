using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FBus.Api.Features.Trips.Repositories;

public sealed class TripRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<IReadOnlyList<TripSummaryResponse>> SearchAsync(
        DateOnly serviceDate,
        TripDirection? direction,
        Guid? originStopId,
        Guid? destinationStopId,
        string? slotKey,
        Guid currentUserId,
        bool includeDraft,
        CancellationToken ct = default)
    {
        var query = _db.Trips
            .AsNoTracking()
            .Where(t => t.ServiceDate == serviceDate);

        // Bản nháp chỉ ADMIN (includeDraft) mới thấy; mọi vai trò khác coi như không tồn tại.
        if (!includeDraft)
        {
            query = query.Where(t => t.Status != TripStatus.DRAFT);
        }

        if (direction.HasValue)
        {
            query = query.Where(t => t.Direction == direction.Value);
        }

        if (originStopId.HasValue)
        {
            query = query.Where(t => t.OriginStopId == originStopId.Value);
        }

        if (destinationStopId.HasValue)
        {
            query = query.Where(t => t.DestinationStopId == destinationStopId.Value);
        }

        if (!string.IsNullOrEmpty(slotKey))
        {
            query = query.Where(t => t.SlotKey == slotKey);
        }

        var trips = await query
            .OrderBy(t => t.DepartureTime)
            .ThenBy(t => t.TripCode)
            .Select(t => new
            {
                t.Id,
                t.TripCode,
                t.ServiceDate,
                t.SlotKey,
                t.Direction,
                OriginStop = new TripStopDto(t.OriginStop.Id, t.OriginStop.Code, t.OriginStop.Name),
                DestinationStop = new TripStopDto(t.DestinationStop.Id, t.DestinationStop.Code, t.DestinationStop.Name),
                t.DepartureTime,
                t.VehicleLabel,
                Vehicle = t.Vehicle != null
                    ? new TripVehicleDto(
                        t.Vehicle.Id,
                        t.Vehicle.Name,
                        t.Vehicle.LicensePlate,
                        t.Vehicle.Color,
                        t.Vehicle.Capacity,
                        t.Vehicle.IsActive)
                    : null,
                VehicleSpeedKmh = t.Vehicle != null ? t.Vehicle.AverageSpeedKmh : null,
                t.Capacity,
                t.AvailableSeats,
                t.Status,
            })
            .ToListAsync(ct);

        if (trips.Count == 0)
        {
            return [];
        }

        var tripIds = trips.Select(t => t.Id).ToList();

        var waitlistCounts = await _db.Bookings
            .AsNoTracking()
            .Where(b => tripIds.Contains(b.TripId) && b.Status == BookingStatus.WAITLISTED)
            .GroupBy(b => b.TripId)
            .Select(g => new { TripId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TripId, x => x.Count, ct);

        var myBookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => tripIds.Contains(b.TripId) &&
                        b.StudentId == currentUserId &&
                        (b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.WAITLISTED))
            .Select(b => new
            {
                b.TripId,
                b.Id,
                b.Status,
                WaitlistPosition = b.Status == BookingStatus.WAITLISTED
                    ? (int?)(1 + _db.Bookings.Count(other =>
                        other.TripId == b.TripId &&
                        other.Status == BookingStatus.WAITLISTED &&
                        other.QueueSeq < b.QueueSeq))
                    : null,
            })
            .ToDictionaryAsync(
                x => x.TripId,
                x => new MyTripBookingDto(x.Id, x.Status, x.WaitlistPosition),
                ct);

        var externalStopIds = trips
            .Select(t => t.Direction == TripDirection.TO_CAMPUS ? t.OriginStop.Id : t.DestinationStop.Id)
            .Distinct()
            .ToList();

        var routes = await _db.StopRoutes
            .AsNoTracking()
            .Where(r => externalStopIds.Contains(r.StopId))
            .ToDictionaryAsync(r => r.StopId, r => new { r.DistanceMeters, r.DurationSeconds }, ct);

        return trips
            .Select(t =>
            {
                var externalStopId = t.Direction == TripDirection.TO_CAMPUS
                    ? t.OriginStop.Id
                    : t.DestinationStop.Id;
                DateTimeOffset? estimatedArrival = null;
                if (routes.TryGetValue(externalStopId, out var route))
                {
                    // BR-29: xe có vận tốc thì thời gian = quãng đường ÷ vận tốc, ngược lại dùng thời gian tuyến (BR-28).
                    var travelSeconds = t.VehicleSpeedKmh is > 0
                        ? Math.Round(route.DistanceMeters * 3.6 / (double)t.VehicleSpeedKmh.Value)
                        : route.DurationSeconds;
                    estimatedArrival = t.DepartureTime.AddSeconds(travelSeconds);
                }

                return new TripSummaryResponse(
                    t.Id,
                    t.TripCode,
                    t.ServiceDate,
                    t.SlotKey,
                    t.Direction,
                    t.OriginStop,
                    t.DestinationStop,
                    t.DepartureTime,
                    t.VehicleLabel,
                    t.Capacity,
                    t.AvailableSeats,
                    waitlistCounts.GetValueOrDefault(t.Id),
                    t.Status,
                    myBookings.GetValueOrDefault(t.Id),
                    t.Vehicle,
                    estimatedArrival);
            })
            .ToList();
    }

    public async Task<Dictionary<Guid, Stop>> FindStopsByIdsAsync(
        IReadOnlyCollection<Guid> stopIds,
        CancellationToken ct = default) =>
        await _db.Stops
            .AsNoTracking()
            .Where(s => stopIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);

    public Task<Vehicle?> FindVehicleByIdAsync(Guid vehicleId, CancellationToken ct = default) =>
        _db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vehicleId, ct);

    public Task<bool> HasActiveVehicleConflictAsync(
        DateOnly serviceDate,
        string slotKey,
        TripDirection direction,
        Guid vehicleId,
        Guid? excludeTripId,
        CancellationToken ct = default) =>
        _db.Trips
            .AsNoTracking()
            .AnyAsync(t =>
                t.ServiceDate == serviceDate
                && t.SlotKey == slotKey
                && t.Direction == direction
                && t.VehicleId == vehicleId
                && t.Status != TripStatus.CANCELLED
                && (!excludeTripId.HasValue || t.Id != excludeTripId.Value),
                ct);

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = default) =>
        _db.Database.BeginTransactionAsync(ct);

    public Task<Trip?> FindByIdForUpdateWithStopsAsync(Guid tripId, CancellationToken ct = default) =>
        _db.Trips
            .FromSqlInterpolated($"SELECT * FROM trips WHERE id = {tripId} FOR UPDATE")
            .Include(t => t.OriginStop)
            .Include(t => t.DestinationStop)
            .Include(t => t.Vehicle)
            .FirstOrDefaultAsync(ct);

    public Task<List<Trip>> FindDraftTripsByDateForUpdateAsync(DateOnly serviceDate, CancellationToken ct = default) =>
        _db.Trips
            .FromSqlInterpolated($"SELECT * FROM trips WHERE service_date = {serviceDate} AND status = 'DRAFT' FOR UPDATE")
            .Include(t => t.OriginStop)
            .Include(t => t.DestinationStop)
            .Include(t => t.Vehicle)
            .OrderBy(t => t.DepartureTime)
            .ThenBy(t => t.TripCode)
            .ToListAsync(ct);

    public void Remove(Trip trip) => _db.Trips.Remove(trip);

    public Task<List<Booking>> FindActiveBookingsByTripIdAsync(Guid tripId, CancellationToken ct = default) =>
        _db.Bookings
            .Where(b => b.TripId == tripId
                        && (b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.WAITLISTED))
            .ToListAsync(ct);

    public Task<int> CountWaitlistedAsync(Guid tripId, CancellationToken ct = default) =>
        _db.Bookings
            .AsNoTracking()
            .CountAsync(b => b.TripId == tripId && b.Status == BookingStatus.WAITLISTED, ct);

    public void Add(Trip trip) => _db.Trips.Add(trip);

    public void AddNotifications(IEnumerable<Notification> notifications) =>
        _db.Notifications.AddRange(notifications);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

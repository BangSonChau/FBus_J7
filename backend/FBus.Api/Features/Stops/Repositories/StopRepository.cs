using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Stops.Repositories;

public sealed class StopRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<IReadOnlyList<Stop>> GetStopsAsync(bool includeInactive, CancellationToken ct = default)
    {
        var query = _db.Stops.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(s => s.IsActive);
        }

        return await query
            .OrderByDescending(s => s.IsCampus)
            .ThenBy(s => s.Code)
            .ToListAsync(ct);
    }

    public Task<Stop?> FindByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Stops.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<bool> ExistsByCodeAsync(string normalizedCode, CancellationToken ct = default) =>
        _db.Stops.AnyAsync(s => s.Code.ToUpper() == normalizedCode, ct);

    /// <summary>Đếm chuyến mà trạm là điểm đầu hoặc điểm cuối, theo các trạng thái cho trước.</summary>
    public Task<int> CountTripsByStopAsync(Guid stopId, TripStatus[] statuses, CancellationToken ct = default) =>
        _db.Trips.CountAsync(
            t => (t.OriginStopId == stopId || t.DestinationStopId == stopId) && statuses.Contains(t.Status),
            ct);

    /// <summary>Số chuyến theo trạm (đầu hoặc cuối) cho mọi trạm — một lượt thay vì N+1.</summary>
    public async Task<Dictionary<Guid, int>> CountTripsPerStopAsync(TripStatus[] statuses, CancellationToken ct = default)
    {
        var asOrigin = await _db.Trips
            .Where(t => statuses.Contains(t.Status))
            .GroupBy(t => t.OriginStopId)
            .Select(g => new { StopId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var asDestination = await _db.Trips
            .Where(t => statuses.Contains(t.Status))
            .GroupBy(t => t.DestinationStopId)
            .Select(g => new { StopId = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var counts = new Dictionary<Guid, int>();
        foreach (var row in asOrigin.Concat(asDestination))
        {
            counts[row.StopId] = counts.GetValueOrDefault(row.StopId) + row.Count;
        }

        return counts;
    }

    /// <summary>Vé active (CONFIRMED/WAITLISTED) trên các chuyến OPEN đi qua trạm — người cần báo khi đổi thông tin điểm đón.</summary>
    public Task<List<Booking>> FindActiveBookingsOnOpenTripsAsync(Guid stopId, CancellationToken ct = default) =>
        _db.Bookings
            .AsNoTracking()
            .Include(b => b.Trip)
            .Where(b => (b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.WAITLISTED)
                        && b.Trip.Status == TripStatus.OPEN
                        && (b.Trip.OriginStopId == stopId || b.Trip.DestinationStopId == stopId))
            .ToListAsync(ct);

    public async Task DeleteRouteAsync(Guid stopId, CancellationToken ct = default)
    {
        var route = await _db.StopRoutes.FirstOrDefaultAsync(r => r.StopId == stopId, ct);
        if (route is not null)
        {
            _db.StopRoutes.Remove(route);
        }
    }

    /// <summary>Xóa mọi tuyến đã lưu (cùng transaction với SaveChangesAsync): mọi tuyến đều kết thúc ở trạm trường nên đổi tọa độ trường làm tất cả lỗi thời.</summary>
    public async Task DeleteAllRoutesAsync(CancellationToken ct = default)
    {
        var routes = await _db.StopRoutes.ToListAsync(ct);
        _db.StopRoutes.RemoveRange(routes);
    }

    public void AddNotifications(IEnumerable<Notification> notifications) => _db.Notifications.AddRange(notifications);

    public void Add(Stop stop) => _db.Stops.Add(stop);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

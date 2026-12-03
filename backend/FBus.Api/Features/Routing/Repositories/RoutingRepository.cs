using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Routing.Repositories;

public sealed class RoutingRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public Task<Stop?> FindStopByIdAsync(Guid stopId, CancellationToken ct = default) =>
        _db.Stops.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stopId, ct);

    public Task<Stop?> FindActiveCampusWithCoordinatesAsync(CancellationToken ct = default) =>
        _db.Stops
            .AsNoTracking()
            .Where(s => s.IsCampus && s.IsActive && s.Latitude.HasValue && s.Longitude.HasValue)
            .OrderBy(s => s.Code)
            .FirstOrDefaultAsync(ct);

    public async Task UpsertRouteAsync(StopRoute route, CancellationToken ct = default)
    {
        var existing = await _db.StopRoutes.FirstOrDefaultAsync(r => r.StopId == route.StopId, ct);
        if (existing is null)
        {
            _db.StopRoutes.Add(route);
        }
        else
        {
            existing.DistanceMeters = route.DistanceMeters;
            existing.DurationSeconds = route.DurationSeconds;
            existing.Geometry = route.Geometry;
            existing.Source = route.Source;
            existing.ComputedAt = route.ComputedAt;
        }

        await _db.SaveChangesAsync(ct);
    }

    public Task<List<StopRoute>> GetAllRoutesAsync(CancellationToken ct = default) =>
        _db.StopRoutes
            .AsNoTracking()
            .OrderBy(r => r.StopId)
            .ToListAsync(ct);
}

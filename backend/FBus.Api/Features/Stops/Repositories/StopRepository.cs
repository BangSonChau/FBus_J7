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

    public void Add(Stop stop) => _db.Stops.Add(stop);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

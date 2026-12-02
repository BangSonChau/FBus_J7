using FBus.Api.Features.Violations.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Violations.Repositories;

public sealed class ViolationRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public Task<User?> FindStudentByIdAsync(Guid studentId, CancellationToken ct = default) =>
        _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == studentId && u.Role == UserRole.STUDENT, ct);

    public Task<User?> FindStudentForUpdateAsync(Guid studentId, CancellationToken ct = default) =>
        _db.Users
            .FirstOrDefaultAsync(u => u.Id == studentId && u.Role == UserRole.STUDENT, ct);

    public async Task<IReadOnlyList<NoShowViolationItemDto>> ListByStudentIdAsync(
        Guid studentId,
        CancellationToken ct = default) =>
        await _db.NoShowViolations
            .AsNoTracking()
            .Where(v => v.StudentId == studentId)
            .OrderByDescending(v => v.OccurredAt)
            .ThenByDescending(v => v.Id)
            .Select(v => new NoShowViolationItemDto(
                v.Id,
                v.BookingId,
                v.TripId,
                v.Trip.TripCode,
                v.OccurredAt))
            .ToListAsync(ct);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

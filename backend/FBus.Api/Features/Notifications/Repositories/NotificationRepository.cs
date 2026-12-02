using FBus.Api.Features.Notifications.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Notifications.Repositories;

public sealed class NotificationRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<NotificationListResponse> GetMineAsync(Guid userId, bool unreadOnly, CancellationToken ct = default)
    {
        var query = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var unreadCount = await query.CountAsync(n => !n.IsRead, ct);

        var items = await (unreadOnly ? query.Where(n => !n.IsRead) : query)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Select(n => ToResponse(n))
            .ToListAsync(ct);

        return new NotificationListResponse(unreadCount, items);
    }

    public Task<Notification?> FindAsync(Guid notificationId, CancellationToken ct = default) =>
        _db.Notifications.AsNoTracking().FirstOrDefaultAsync(n => n.Id == notificationId, ct);

    /// <summary>Đặt isRead = true (idempotent: đã đọc rồi thì không đổi gì).</summary>
    public Task<int> MarkReadAsync(Guid notificationId, CancellationToken ct = default) =>
        _db.Notifications
            .Where(n => n.Id == notificationId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);

    public Task<int> MarkAllReadAsync(Guid userId, CancellationToken ct = default) =>
        _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);

    public static NotificationResponse ToResponse(Notification n) => new(
        n.Id, n.Type, n.Title, n.Message, n.RelatedTripId, n.RelatedBookingId, n.IsRead, n.CreatedAt);
}

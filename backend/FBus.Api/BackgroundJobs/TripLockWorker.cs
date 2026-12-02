using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.BackgroundJobs;

/// <summary>
/// BR-17: mỗi phút chốt danh sách các chuyến OPEN đã tới mốc T-12h (→ LOCKED),
/// chuyển vé WAITLISTED còn lại sang EXPIRED và gửi WAITLIST_EXPIRED.
/// </summary>
public sealed class TripLockWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<TripLockWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan LockBeforeDeparture = TimeSpan.FromHours(12);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            try
            {
                await LockDueTripsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "TripLockWorker: lượt chốt danh sách thất bại, thử lại ở lượt sau.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Một lượt chốt danh sách; trả về số chuyến vừa khóa. Idempotent: chuyến đã LOCKED không bị xử lý lại.</summary>
    public async Task<int> LockDueTripsAsync(CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = timeProvider.GetUtcNow();
        var cutoff = now + LockBeforeDeparture;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // UPDATE có điều kiện status='OPEN' giữ row lock tới commit ⇒ luồng đặt vé (cũng UPDATE ... status='OPEN') phải chờ rồi thấy LOCKED.
        var lockedTripIds = await db.Database
            .SqlQuery<Guid>($"""
                UPDATE trips
                SET status = 'LOCKED', updated_at = {now}
                WHERE status = 'OPEN' AND departure_time <= {cutoff}
                RETURNING id AS "Value"
                """)
            .ToListAsync(ct);

        if (lockedTripIds.Count == 0)
        {
            return 0;
        }

        var waitlisted = await db.Bookings
            .Include(b => b.Trip)
            .Where(b => lockedTripIds.Contains(b.TripId) && b.Status == BookingStatus.WAITLISTED)
            .ToListAsync(ct);

        foreach (var booking in waitlisted)
        {
            booking.Status = BookingStatus.EXPIRED;
            booking.UpdatedAt = now;
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = booking.StudentId,
                Type = NotificationType.WAITLIST_EXPIRED,
                Title = "Vé chờ đã hết hạn",
                Message = $"Chuyến {booking.Trip.TripCode} khởi hành lúc "
                          + $"{booking.Trip.DepartureTime.ToOffset(VietnamOffset):HH:mm dd/MM/yyyy} đã chốt danh sách. "
                          + "Vé chờ của bạn chưa được đẩy lên nên đã hết hạn.",
                RelatedTripId = booking.TripId,
                RelatedBookingId = booking.Id,
                CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation(
            "TripLockWorker: khóa {TripCount} chuyến, hết hạn {BookingCount} vé chờ.",
            lockedTripIds.Count, waitlisted.Count);
        return lockedTripIds.Count;
    }
}

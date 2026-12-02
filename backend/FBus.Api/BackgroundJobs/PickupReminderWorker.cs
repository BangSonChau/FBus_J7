using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.BackgroundJobs;

/// <summary>
/// BR-23: mỗi 5 phút nhắc giờ đón (PICKUP_REMINDER) cho sinh viên giữ vé CONFIRMED của các chuyến
/// sắp chạy trong vòng 45 phút. Mỗi chuyến chỉ nhắc 1 lần nhờ trips.reminder_sent_at.
/// </summary>
public sealed class PickupReminderWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<PickupReminderWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan RemindBeforeDeparture = TimeSpan.FromMinutes(45);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private const int MaxMessageLength = 500;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            try
            {
                await RemindDueTripsAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "PickupReminderWorker: lượt nhắc giờ đón thất bại, thử lại ở lượt sau.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Một lượt nhắc; trả về số chuyến vừa được nhắc. Idempotent: chuyến đã có reminder_sent_at bị bỏ qua.</summary>
    public async Task<int> RemindDueTripsAsync(CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = timeProvider.GetUtcNow();
        var horizon = now + RemindBeforeDeparture;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // "Chiếm" chuyến bằng 1 câu UPDATE có điều kiện: 2 worker chạy đồng thời thì chỉ 1 bên nhận được dòng ⇒ không nhắc trùng.
        var dueTripIds = await db.Database
            .SqlQuery<Guid>($"""
                UPDATE trips
                SET reminder_sent_at = {now}, updated_at = {now}
                WHERE status IN ('OPEN', 'LOCKED')
                  AND reminder_sent_at IS NULL
                  AND departure_time > {now}
                  AND departure_time <= {horizon}
                RETURNING id AS "Value"
                """)
            .ToListAsync(ct);

        if (dueTripIds.Count == 0)
        {
            return 0;
        }

        var tickets = await db.Bookings
            .Include(b => b.Trip).ThenInclude(t => t.OriginStop)
            .Include(b => b.Trip).ThenInclude(t => t.DestinationStop)
            .Where(b => dueTripIds.Contains(b.TripId) && b.Status == BookingStatus.CONFIRMED)
            .ToListAsync(ct);

        foreach (var ticket in tickets)
        {
            var trip = ticket.Trip;
            var message = $"Chuyến {trip.TripCode} ({trip.OriginStop.Name} → {trip.DestinationStop.Name}) "
                          + $"khởi hành lúc {trip.DepartureTime.ToOffset(VietnamOffset):HH:mm dd/MM/yyyy}. "
                          + "Vui lòng có mặt đúng giờ tại điểm đón.";

            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = ticket.StudentId,
                Type = NotificationType.PICKUP_REMINDER,
                Title = "Sắp tới giờ đón",
                Message = message.Length <= MaxMessageLength ? message : message[..MaxMessageLength],
                RelatedTripId = trip.Id,
                RelatedBookingId = ticket.Id,
                CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation(
            "PickupReminderWorker: nhắc {TripCount} chuyến, {TicketCount} vé.", dueTripIds.Count, tickets.Count);
        return dueTripIds.Count;
    }
}

using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Common;

/// <summary>
/// BR-14 dùng chung cho Bookings (hủy vé, đổi chuyến) và Trips (tăng sức chứa, đổi xe) — ≥ 2 tính năng nên đặt ở Common.
/// Luôn gọi trong transaction đã khóa dòng trip.
/// </summary>
public sealed class WaitlistPromoter(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    /// <summary>
    /// Đẩy người đứng đầu hàng chờ hợp lệ lên CONFIRMED kèm thông báo WAITLIST_PROMOTED;
    /// bỏ qua sinh viên đang bị ban (EXPIRED + WAITLIST_EXPIRED), hoặc trả lại 1 ghế nếu hết người chờ.
    /// Dùng lại được cho cả cancel và switch-trip trong cùng transaction đã khóa dòng trip.
    /// </summary>
    public async Task PromoteNextEligibleWaitlistOrReleaseSeatAsync(
        Trip trip,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        var waitlistCandidates = await _db.Bookings
            .Include(b => b.Student)
            .Where(b => b.TripId == trip.Id && b.Status == BookingStatus.WAITLISTED)
            .OrderBy(b => b.QueueSeq)
            .ToListAsync(ct);

        foreach (var candidate in waitlistCandidates)
        {
            var isBanned = candidate.Student.BookingBannedUntil.HasValue
                           && candidate.Student.BookingBannedUntil.Value > now;

            if (isBanned)
            {
                candidate.Status = BookingStatus.EXPIRED;
                candidate.UpdatedAt = now;

                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = candidate.StudentId,
                    Type = NotificationType.WAITLIST_EXPIRED,
                    Title = "Hết hạn vé hàng chờ",
                    Message = $"Vé hàng chờ chuyến {trip.TripCode} đã hết hạn do tài khoản đang bị tạm khóa quyền đặt chỗ.",
                    RelatedTripId = trip.Id,
                    RelatedBookingId = candidate.Id,
                    IsRead = false,
                    CreatedAt = now,
                });

                continue;
            }

            candidate.Status = BookingStatus.CONFIRMED;
            candidate.QueueSeq = null;
            candidate.UpdatedAt = now;

            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = candidate.StudentId,
                Type = NotificationType.WAITLIST_PROMOTED,
                Title = "Đã có chỗ chính thức từ hàng chờ",
                Message = $"Bạn đã được đẩy từ hàng chờ lên vé chính thức cho chuyến {trip.TripCode}. Nếu không còn nhu cầu đi, vui lòng chủ động hủy vé trước mốc chốt danh sách 12 giờ trước giờ khởi hành để nhường chỗ cho người tiếp theo.",
                RelatedTripId = trip.Id,
                RelatedBookingId = candidate.Id,
                IsRead = false,
                CreatedAt = now,
            });

            await _db.SaveChangesAsync(ct);
            return;
        }

        trip.AvailableSeats += 1;
        trip.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
    }
}

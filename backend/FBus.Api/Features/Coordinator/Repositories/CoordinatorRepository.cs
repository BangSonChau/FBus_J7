using FBus.Api.Common;
using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Coordinator.Repositories;

public sealed class CoordinatorRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public async Task<RosterResponse?> GetRosterAsync(Guid tripId, CancellationToken ct = default)
    {
        var trip = await _db.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle)
            .FirstOrDefaultAsync(t => t.Id == tripId, ct);
        if (trip is null || trip.Status == TripStatus.DRAFT)
        {
            return null;
        }

        var rows = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.TripId == tripId
                        && (b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.BOARDED
                            || b.Status == BookingStatus.NO_SHOW || b.Status == BookingStatus.WAITLISTED))
            .Select(b => new
            {
                b.Id,
                b.StudentId,
                b.Student.StudentCode,
                b.Student.FullName,
                b.Status,
                b.BoardedAt,
                b.QueueSeq,
                b.CreatedAt,
            })
            .ToListAsync(ct);

        var confirmedList = rows
            .Where(r => r.Status != BookingStatus.WAITLISTED)
            .OrderBy(r => r.FullName).ThenBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new RosterTicketDto(r.Id, r.StudentId, r.StudentCode, r.FullName, r.Status, r.BoardedAt))
            .ToList();

        var waitlist = rows
            .Where(r => r.Status == BookingStatus.WAITLISTED)
            .OrderBy(r => r.QueueSeq).ThenBy(r => r.CreatedAt)
            .Select((r, i) => new RosterWaitlistDto(
                r.Id, r.StudentId, r.StudentCode, r.FullName, r.QueueSeq ?? 0, i + 1, r.Status))
            .ToList();

        var counts = CountsOf(rows.Select(r => r.Status));
        return new RosterResponse(ToRosterTrip(trip, counts), confirmedList, waitlist);
    }

    /// <summary>LOCKED → BOARDING (UC-04). Khóa dòng trip để tuần tự hóa với điểm danh.</summary>
    public async Task<StartBoardingAttempt> TryStartBoardingAsync(Guid tripId, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var trip = await LockTripAsync(tripId, ct);
        if (trip is null)
        {
            return new StartBoardingAttempt(CoordinatorOutcome.NotFound);
        }

        if (trip.Status != TripStatus.LOCKED)
        {
            return new StartBoardingAttempt(CoordinatorOutcome.InvalidState);
        }

        // BR-04: xe đã tắt thì Admin phải đổi xe (hoặc hủy chuyến) trước; chuyến cũ vehicle_id = NULL bỏ qua.
        if (trip.VehicleId is { } vehicleId && await _db.Vehicles.AnyAsync(v => v.Id == vehicleId && !v.IsActive, ct))
        {
            return new StartBoardingAttempt(CoordinatorOutcome.InvalidState);
        }

        trip.Status = TripStatus.BOARDING;
        trip.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var counts = await GetCountsAsync(tripId, ct);
        await tx.CommitAsync(ct);
        return new StartBoardingAttempt(CoordinatorOutcome.Ok, ToRosterTrip(trip, counts));
    }

    public async Task<AttendanceAttempt> TrySetAttendanceAsync(
        Guid tripId,
        Guid bookingId,
        BookingStatus target,
        Guid coordinatorId,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var trip = await LockTripAsync(tripId, ct);
        if (trip is null)
        {
            return new AttendanceAttempt(CoordinatorOutcome.NotFound);
        }

        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId && b.TripId == tripId, ct);
        if (booking is null)
        {
            return new AttendanceAttempt(CoordinatorOutcome.NotFound);
        }

        if (trip.Status != TripStatus.BOARDING
            || booking.Status is not (BookingStatus.CONFIRMED or BookingStatus.BOARDED or BookingStatus.NO_SHOW))
        {
            return new AttendanceAttempt(CoordinatorOutcome.InvalidState);
        }

        if (booking.Status != target)
        {
            booking.Status = target;
            booking.BoardedAt = target == BookingStatus.BOARDED ? now : null;
            booking.CheckedBy = target == BookingStatus.CONFIRMED ? null : coordinatorId;
            booking.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
        }

        var counts = await GetCountsAsync(tripId, ct);
        await tx.CommitAsync(ct);

        return new AttendanceAttempt(
            CoordinatorOutcome.Ok,
            new AttendanceResponse(
                booking.Id, booking.Status, booking.BoardedAt, booking.CheckedBy,
                counts.BoardedCount, counts.ConfirmedCount, counts.NoShowCount, trip.Capacity));
    }

    /// <summary>
    /// Hoàn tất chuyến (BOARDING → COMPLETED): chốt mọi vé CONFIRMED còn lại sang NO_SHOW,
    /// ghi NoShowViolation, đếm vi phạm trong 30 ngày gần nhất và gửi cảnh báo / tạm khóa 7 ngày (BR-20..BR-23).
    /// </summary>
    public async Task<CompleteTripAttempt> TryCompleteTripAsync(
        Guid tripId,
        Guid coordinatorId,
        DateTimeOffset now,
        int violationWindowDays,
        int maxNoShowThreshold,
        int banDurationDays,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var trip = await LockTripAsync(tripId, ct);
        if (trip is null)
        {
            return new CompleteTripAttempt(CoordinatorOutcome.NotFound);
        }

        if (trip.Status != TripStatus.BOARDING)
        {
            return new CompleteTripAttempt(CoordinatorOutcome.InvalidState);
        }

        var bookings = await _db.Bookings
            .Where(b => b.TripId == tripId
                        && (b.Status == BookingStatus.CONFIRMED
                            || b.Status == BookingStatus.BOARDED
                            || b.Status == BookingStatus.NO_SHOW))
            .ToListAsync(ct);

        foreach (var booking in bookings.Where(b => b.Status == BookingStatus.CONFIRMED))
        {
            booking.Status = BookingStatus.NO_SHOW;
            booking.CheckedBy = coordinatorId;
            booking.UpdatedAt = now;
        }

        trip.Status = TripStatus.COMPLETED;
        trip.UpdatedAt = now;

        var noShowBookings = bookings.Where(b => b.Status == BookingStatus.NO_SHOW).ToList();
        var boardedCount = bookings.Count(b => b.Status == BookingStatus.BOARDED);

        if (noShowBookings.Count > 0)
        {
            var noShowIds = noShowBookings.Select(b => b.Id).ToList();
            var existingViolationBookingIds = (await _db.NoShowViolations
                    .Where(v => noShowIds.Contains(v.BookingId))
                    .Select(v => v.BookingId)
                    .ToListAsync(ct))
                .ToHashSet();

            var newlyViolatedBookings = noShowBookings
                .Where(b => !existingViolationBookingIds.Contains(b.Id))
                .ToList();

            foreach (var booking in newlyViolatedBookings)
            {
                _db.NoShowViolations.Add(new NoShowViolation
                {
                    Id = Guid.NewGuid(),
                    StudentId = booking.StudentId,
                    BookingId = booking.Id,
                    TripId = trip.Id,
                    OccurredAt = now,
                });
            }

            await _db.SaveChangesAsync(ct);

            if (newlyViolatedBookings.Count > 0)
            {
                var windowStart = now.AddDays(-violationWindowDays);
                var banUntil = now.AddDays(banDurationDays);
                var affectedStudents = newlyViolatedBookings
                    .GroupBy(b => b.StudentId)
                    .ToDictionary(g => g.Key, g => g.First().Id);

                var studentIds = affectedStudents.Keys.ToList();
                var students = await _db.Users
                    .Where(u => studentIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, ct);

                var recentCounts = await _db.NoShowViolations
                    .Where(v => studentIds.Contains(v.StudentId) && v.OccurredAt >= windowStart)
                    .GroupBy(v => v.StudentId)
                    .Select(g => new { StudentId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.StudentId, x => x.Count, ct);

                foreach (var (studentId, sampleBookingId) in affectedStudents)
                {
                    if (!students.TryGetValue(studentId, out var student))
                    {
                        continue;
                    }

                    var violationCount = recentCounts.GetValueOrDefault(studentId, 1);

                    if (violationCount >= maxNoShowThreshold)
                    {
                        if (!student.BookingBannedUntil.HasValue || student.BookingBannedUntil.Value < banUntil)
                        {
                            student.BookingBannedUntil = banUntil;
                        }

                        _db.Notifications.Add(new Notification
                        {
                            Id = Guid.NewGuid(),
                            UserId = studentId,
                            Type = NotificationType.BOOKING_RESTRICTED,
                            Title = $"Tạm khóa quyền đặt chỗ {banDurationDays} ngày",
                            Message = $"Bạn đã vắng mặt {violationCount} lần trong {violationWindowDays} ngày gần nhất (chuyến {trip.TripCode}). Quyền đặt chỗ bị tạm khóa {banDurationDays} ngày.",
                            RelatedTripId = trip.Id,
                            RelatedBookingId = sampleBookingId,
                            IsRead = false,
                            CreatedAt = now,
                        });
                    }
                    else
                    {
                        _db.Notifications.Add(new Notification
                        {
                            Id = Guid.NewGuid(),
                            UserId = studentId,
                            Type = NotificationType.NO_SHOW_WARNING,
                            Title = $"Cảnh báo vắng mặt (lần {violationCount}/{maxNoShowThreshold})",
                            Message = $"Bạn đã vắng mặt trên chuyến {trip.TripCode}. Tổng số lần vắng mặt trong {violationWindowDays} ngày gần nhất: {violationCount}/{maxNoShowThreshold}. Đạt {maxNoShowThreshold} lần sẽ bị tạm khóa đặt chỗ {banDurationDays} ngày.",
                            RelatedTripId = trip.Id,
                            RelatedBookingId = sampleBookingId,
                            IsRead = false,
                            CreatedAt = now,
                        });
                    }
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new CompleteTripAttempt(
            CoordinatorOutcome.Ok,
            new CompleteTripResponse(trip.Id, trip.Status, boardedCount, noShowBookings.Count, trip.Capacity));
    }

    // Bản nháp (DRAFT) coi như không tồn tại với điều phối viên.
    private Task<Trip?> LockTripAsync(Guid tripId, CancellationToken ct) =>
        _db.Trips
            .FromSqlInterpolated($"SELECT * FROM trips WHERE id = {tripId} AND status <> 'DRAFT' FOR UPDATE")
            .Include(t => t.Vehicle)
            .FirstOrDefaultAsync(ct);

    private async Task<TripCountsDto> GetCountsAsync(Guid tripId, CancellationToken ct) =>
        CountsOf(await _db.Bookings.Where(b => b.TripId == tripId).Select(b => b.Status).ToListAsync(ct));

    private static TripCountsDto CountsOf(IEnumerable<BookingStatus> statuses)
    {
        int confirmed = 0, boarded = 0, noShow = 0, waitlist = 0;
        foreach (var status in statuses)
        {
            switch (status)
            {
                case BookingStatus.CONFIRMED: confirmed++; break;
                case BookingStatus.BOARDED: confirmed++; boarded++; break;
                case BookingStatus.NO_SHOW: confirmed++; noShow++; break;
                case BookingStatus.WAITLISTED: waitlist++; break;
            }
        }

        return new TripCountsDto(confirmed, boarded, noShow, waitlist);
    }

    private static RosterTripDto ToRosterTrip(Trip trip, TripCountsDto c) => new(
        trip.Id,
        trip.TripCode,
        trip.Status,
        trip.Capacity,
        c.ConfirmedCount,
        c.BoardedCount,
        c.NoShowCount,
        c.WaitlistCount,
        trip.Vehicle is not null
            ? new TripVehicleDto(
                trip.Vehicle.Id,
                trip.Vehicle.Name,
                trip.Vehicle.LicensePlate,
                trip.Vehicle.Color,
                trip.Vehicle.Capacity,
                trip.Vehicle.IsActive)
            : null);
}

public enum CoordinatorOutcome
{
    Ok,
    NotFound,
    InvalidState,
}

public sealed record StartBoardingAttempt(CoordinatorOutcome Outcome, RosterTripDto? Trip = null);

public sealed record AttendanceAttempt(CoordinatorOutcome Outcome, AttendanceResponse? Response = null);

public sealed record CompleteTripAttempt(CoordinatorOutcome Outcome, CompleteTripResponse? Response = null);

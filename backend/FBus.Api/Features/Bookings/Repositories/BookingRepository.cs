using FBus.Api.Common;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Infrastructure;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FBus.Api.Features.Bookings.Repositories;

public sealed class BookingRepository(AppDbContext db)
{
    private readonly AppDbContext _db = db;

    public Task<User?> FindUserByIdAsync(Guid userId, CancellationToken ct = default) =>
        _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);

    public Task<Trip?> FindTripByIdAsync(Guid tripId, CancellationToken ct = default) =>
        _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId, ct);

    public Task<Booking?> FindBookingWithTripAsync(Guid bookingId, CancellationToken ct = default) =>
        _db.Bookings
            .AsNoTracking()
            .Include(b => b.Trip)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

    public async Task<CancelBookingAttemptResult> TryCancelBookingAsync(
        Guid bookingId,
        Guid tripId,
        DateTimeOffset now,
        int tripLockHours,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // Khóa dòng trip trước để tuần tự hóa thao tác hủy + đẩy hàng chờ trên cùng chuyến.
        var trip = await _db.Trips
            .FromSqlInterpolated($"SELECT * FROM trips WHERE id = {tripId} FOR UPDATE")
            .FirstOrDefaultAsync(ct);

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (trip is null || booking is null)
        {
            return CancelBookingAttemptResult.NotFound();
        }

        if (booking.Status is not (BookingStatus.CONFIRMED or BookingStatus.WAITLISTED))
        {
            return CancelBookingAttemptResult.InvalidState();
        }

        if (trip.Status != TripStatus.OPEN || now >= trip.DepartureTime.AddHours(-tripLockHours))
        {
            return CancelBookingAttemptResult.WindowClosed();
        }

        var wasConfirmed = booking.Status == BookingStatus.CONFIRMED;
        booking.Status = BookingStatus.CANCELLED;
        booking.CancelledAt = now;
        booking.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);

        if (wasConfirmed)
        {
            await PromoteNextEligibleWaitlistOrReleaseSeatAsync(trip, now, ct);
        }

        await tx.CommitAsync(ct);

        return CancelBookingAttemptResult.Succeeded(
            new CancelBookingResponse(booking.Id, booking.Status, booking.CancelledAt.Value));
    }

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

    /// <summary>
    /// BR-10/BR-11: đổi chuyến nguyên tử trong 1 transaction. Trừ ghế chuyến đích thất bại ⇒ không commit, vé cũ giữ nguyên.
    /// Khóa cả 2 dòng trip theo thứ tự id để 2 lượt đổi chéo nhau (A→B và B→A) không deadlock.
    /// </summary>
    public async Task<SwitchTripAttemptResult> TrySwitchTripAsync(
        Guid bookingId,
        Guid sourceTripId,
        Guid targetTripId,
        DateTimeOffset now,
        int tripLockHours,
        DateOnly maxServiceDate,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var trips = await _db.Trips
            .FromSqlInterpolated($"SELECT * FROM trips WHERE id IN ({sourceTripId}, {targetTripId}) ORDER BY id FOR UPDATE")
            .ToListAsync(ct);
        var source = trips.SingleOrDefault(t => t.Id == sourceTripId);
        var target = trips.SingleOrDefault(t => t.Id == targetTripId);
        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (source is null || target is null || booking is null
            || source.Status == TripStatus.DRAFT || target.Status == TripStatus.DRAFT)
        {
            return SwitchTripAttemptResult.Of(SwitchTripOutcome.NotFound);
        }

        if (booking.TripId != sourceTripId || booking.Status is not (BookingStatus.CONFIRMED or BookingStatus.WAITLISTED))
        {
            return SwitchTripAttemptResult.Of(SwitchTripOutcome.InvalidState);
        }

        if (source.Status != TripStatus.OPEN || now >= source.DepartureTime.AddHours(-tripLockHours))
        {
            return SwitchTripAttemptResult.Of(SwitchTripOutcome.SourceWindowClosed);
        }

        if (target.Status != TripStatus.OPEN
            || now >= target.DepartureTime.AddHours(-tripLockHours)
            || target.ServiceDate > maxServiceDate)
        {
            return SwitchTripAttemptResult.Of(SwitchTripOutcome.TargetWindowClosed);
        }

        var seatTaken = await _db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE trips
            SET available_seats = available_seats - 1, updated_at = {now}
            WHERE id = {targetTripId} AND status = 'OPEN' AND available_seats > 0
            """, ct);

        if (seatTaken == 0)
        {
            return SwitchTripAttemptResult.Of(SwitchTripOutcome.TargetFull);
        }

        var wasConfirmed = booking.Status == BookingStatus.CONFIRMED;
        booking.Status = BookingStatus.CANCELLED;
        booking.CancelledAt = now;
        booking.UpdatedAt = now;
        await _db.SaveChangesAsync(ct); // vé cũ phải hết active trước khi tạo vé mới (ux_bookings_active_slot, BR-09)

        if (wasConfirmed)
        {
            await PromoteNextEligibleWaitlistOrReleaseSeatAsync(source, now, ct);
        }

        var newBooking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = target.Id,
            StudentId = booking.StudentId,
            ServiceDate = target.ServiceDate,
            SlotKey = target.SlotKey,
            Direction = target.Direction,
            Status = BookingStatus.CONFIRMED,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Bookings.Add(newBooking);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return SwitchTripAttemptResult.Switched(new SwitchTripResponse(
            booking.Id,
            new SwitchTripNewBookingDto(newBooking.Id, newBooking.TripId, newBooking.Status)));
    }

    public async Task<IReadOnlyList<MyBookingRow>> GetMyBookingsAsync(
        Guid studentId,
        BookingStatusGroup? statusGroup,
        CancellationToken ct = default)
    {
        var query = _db.Bookings
            .AsNoTracking()
            .Where(b => b.StudentId == studentId);

        query = statusGroup switch
        {
            BookingStatusGroup.ACTIVE => query.Where(b =>
                b.Status == BookingStatus.CONFIRMED || b.Status == BookingStatus.WAITLISTED),
            BookingStatusGroup.HISTORY => query.Where(b =>
                b.Status != BookingStatus.CONFIRMED && b.Status != BookingStatus.WAITLISTED),
            _ => query,
        };

        return await query
            .OrderByDescending(b => b.Trip.DepartureTime)
            .ThenByDescending(b => b.CreatedAt)
            .Select(b => new MyBookingRow(
                b.Id,
                b.Status,
                b.Status == BookingStatus.WAITLISTED && b.QueueSeq.HasValue
                    ? _db.Bookings.Count(other =>
                        other.TripId == b.TripId
                        && other.Status == BookingStatus.WAITLISTED
                        && other.QueueSeq.HasValue
                        && other.QueueSeq < b.QueueSeq) + 1
                    : null,
                b.BoardedAt,
                b.CancelledAt,
                b.CreatedAt,
                new MyBookingTripDto(
                    b.Trip.Id,
                    b.Trip.TripCode,
                    b.Trip.ServiceDate,
                    b.Trip.SlotKey,
                    b.Trip.Direction,
                    new MyBookingStopDto(b.Trip.OriginStop.Id, b.Trip.OriginStop.Code, b.Trip.OriginStop.Name),
                    new MyBookingStopDto(b.Trip.DestinationStop.Id, b.Trip.DestinationStop.Code, b.Trip.DestinationStop.Name),
                    b.Trip.DepartureTime,
                    b.Trip.VehicleLabel,
                    b.Trip.Vehicle != null
                        ? new TripVehicleDto(
                            b.Trip.Vehicle.Id,
                            b.Trip.Vehicle.Name,
                            b.Trip.Vehicle.LicensePlate,
                            b.Trip.Vehicle.Color,
                            b.Trip.Vehicle.Capacity,
                            b.Trip.Vehicle.IsActive)
                        : null,
                    b.Trip.Status)))
            .ToListAsync(ct);
    }

    public async Task<CreateBookingAttemptResult> TryCreateBookingAsync(
        Trip trip,
        Guid studentId,
        bool joinWaitlistIfFull,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var updatedRows = await _db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE trips
            SET available_seats = available_seats - 1, updated_at = {now}
            WHERE id = {trip.Id}
              AND status = 'OPEN'
              AND available_seats > 0
              AND NOT EXISTS (
                  SELECT 1 FROM bookings
                  WHERE trip_id = {trip.Id} AND status = 'WAITLISTED'
              )
            """, ct);

        if (updatedRows == 1)
        {
            var confirmedBooking = new Booking
            {
                Id = Guid.NewGuid(),
                TripId = trip.Id,
                StudentId = studentId,
                ServiceDate = trip.ServiceDate,
                SlotKey = trip.SlotKey,
                Direction = trip.Direction,
                Status = BookingStatus.CONFIRMED,
                QueueSeq = null,
                CreatedAt = now,
                UpdatedAt = now,
            };

            _db.Bookings.Add(confirmedBooking);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return CreateBookingAttemptResult.Succeeded(
                new CreateBookingResponse(
                    confirmedBooking.Id,
                    confirmedBooking.TripId,
                    confirmedBooking.Status,
                    null,
                    confirmedBooking.CreatedAt));
        }

        if (!joinWaitlistIfFull)
        {
            var isOpen = await _db.Trips
                .AsNoTracking()
                .Where(t => t.Id == trip.Id)
                .Select(t => t.Status == TripStatus.OPEN)
                .FirstOrDefaultAsync(ct);

            return isOpen
                ? CreateBookingAttemptResult.TripFull()
                : CreateBookingAttemptResult.WindowClosed();
        }

        var allocatedSeq = await _db.Database
            .SqlQuery<int>($"""
                UPDATE trips
                SET next_queue_seq = next_queue_seq + 1, updated_at = {now}
                WHERE id = {trip.Id} AND status = 'OPEN'
                RETURNING next_queue_seq - 1 AS "Value"
                """)
            .ToListAsync(ct);

        if (allocatedSeq.Count == 0)
        {
            return CreateBookingAttemptResult.WindowClosed();
        }

        var queueSeq = allocatedSeq[0];
        var waitlistedBooking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = BookingStatus.WAITLISTED,
            QueueSeq = queueSeq,
            CreatedAt = now,
            UpdatedAt = now,
        };

        _db.Bookings.Add(waitlistedBooking);
        await _db.SaveChangesAsync(ct);

        var waitlistPosition = await _db.Bookings
            .CountAsync(
                b => b.TripId == trip.Id
                     && b.Status == BookingStatus.WAITLISTED
                     && b.QueueSeq <= queueSeq,
                ct);

        await tx.CommitAsync(ct);

        return CreateBookingAttemptResult.Succeeded(
            new CreateBookingResponse(
                waitlistedBooking.Id,
                waitlistedBooking.TripId,
                waitlistedBooking.Status,
                waitlistPosition,
                waitlistedBooking.CreatedAt));
    }
}

public sealed record CreateBookingAttemptResult(
    CreateBookingOutcome Outcome,
    CreateBookingResponse? Response = null)
{
    public static CreateBookingAttemptResult Succeeded(CreateBookingResponse response) =>
        new(CreateBookingOutcome.Created, response);

    public static CreateBookingAttemptResult TripFull() =>
        new(CreateBookingOutcome.TripFull);

    public static CreateBookingAttemptResult WindowClosed() =>
        new(CreateBookingOutcome.WindowClosed);
}

public enum CreateBookingOutcome
{
    Created,
    TripFull,
    WindowClosed,
}

public sealed record MyBookingRow(
    Guid BookingId,
    BookingStatus Status,
    int? WaitlistPosition,
    DateTimeOffset? BoardedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset CreatedAt,
    MyBookingTripDto Trip);

public sealed record CancelBookingAttemptResult(
    CancelBookingOutcome Outcome,
    CancelBookingResponse? Response = null)
{
    public static CancelBookingAttemptResult Succeeded(CancelBookingResponse response) =>
        new(CancelBookingOutcome.Cancelled, response);

    public static CancelBookingAttemptResult NotFound() =>
        new(CancelBookingOutcome.NotFound);

    public static CancelBookingAttemptResult InvalidState() =>
        new(CancelBookingOutcome.InvalidState);

    public static CancelBookingAttemptResult WindowClosed() =>
        new(CancelBookingOutcome.WindowClosed);
}

public enum CancelBookingOutcome
{
    Cancelled,
    NotFound,
    InvalidState,
    WindowClosed,
}

public enum SwitchTripOutcome
{
    Switched,
    NotFound,
    InvalidState,
    SourceWindowClosed,
    TargetWindowClosed,
    TargetFull,
}

public sealed record SwitchTripAttemptResult(SwitchTripOutcome Outcome, SwitchTripResponse? Response = null)
{
    public static SwitchTripAttemptResult Switched(SwitchTripResponse response) => new(SwitchTripOutcome.Switched, response);

    public static SwitchTripAttemptResult Of(SwitchTripOutcome outcome) => new(outcome);
}

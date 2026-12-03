using FBus.Api.Common;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Bookings.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Bookings.Services;

public sealed class BookingService(BookingRepository repository, TimeProvider timeProvider)
{
    private const int TripLockHours = 12;
    private const int MaxAdvanceBookingDays = 30;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly BookingRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<IReadOnlyList<MyBookingResponse>> GetMyBookingsAsync(
        Guid studentId,
        BookingStatusGroup? statusGroup,
        CancellationToken ct = default)
    {
        var now = _timeProvider.GetUtcNow().ToUniversalTime();
        var rows = await _repository.GetMyBookingsAsync(studentId, statusGroup, ct);

        return rows
            .Select(r =>
            {
                var isActive = r.Status is BookingStatus.CONFIRMED or BookingStatus.WAITLISTED;
                var canCancel = isActive
                                && r.Trip.Status == TripStatus.OPEN
                                && now < r.Trip.DepartureTime.AddHours(-TripLockHours);

                return new MyBookingResponse(
                    r.BookingId,
                    r.Status,
                    r.WaitlistPosition,
                    canCancel,
                    r.BoardedAt,
                    r.CancelledAt,
                    r.CreatedAt,
                    r.Trip);
            })
            .ToList();
    }

    public async Task<CreateBookingResponse> CreateBookingAsync(
        Guid tripId,
        Guid studentId,
        CreateBookingRequest request,
        CancellationToken ct = default)
    {
        var now = _timeProvider.GetUtcNow().ToUniversalTime();

        var student = await _repository.FindUserByIdAsync(studentId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy tài khoản sinh viên.");

        // BR-05: Chỉ sinh viên không đang bị tạm khóa mới được đặt chỗ.
        if (student.BookingBannedUntil.HasValue && student.BookingBannedUntil.Value > now)
        {
            throw new AppException(ErrorCodes.BookingBanned);
        }

        var trip = await _repository.FindTripByIdAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        // Bản nháp chưa công bố: coi như không tồn tại để không lộ cho sinh viên.
        if (trip.Status == TripStatus.DRAFT)
        {
            throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");
        }

        // BR-06: Chuyến phải OPEN, trước mốc chốt danh sách T - 12h và trong phạm vi tối đa 30 ngày.
        var vnToday = DateOnly.FromDateTime(now.ToOffset(VietnamOffset).DateTime);
        if (trip.Status != TripStatus.OPEN
            || now >= trip.DepartureTime.AddHours(-TripLockHours)
            || trip.ServiceDate > vnToday.AddDays(MaxAdvanceBookingDays))
        {
            throw new AppException(ErrorCodes.BookingWindowClosed);
        }

        CreateBookingAttemptResult result;
        try
        {
            result = await _repository.TryCreateBookingAsync(
                trip,
                studentId,
                request.JoinWaitlistIfFull,
                now,
                ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx
                                           && pgEx.SqlState == PostgresErrorCodes.UniqueViolation
                                           && pgEx.ConstraintName == "ux_bookings_active_slot")
        {
            // BR-09: Tối đa 1 vé active trên cùng (student_id, service_date, slot_key, direction).
            throw new AppException(ErrorCodes.SlotConflict);
        }

        return result.Outcome switch
        {
            CreateBookingOutcome.Created => result.Response!,
            CreateBookingOutcome.TripFull => throw new AppException(ErrorCodes.TripFull),
            CreateBookingOutcome.WindowClosed => throw new AppException(ErrorCodes.BookingWindowClosed),
            _ => throw new InvalidOperationException($"Unexpected booking outcome: {result.Outcome}"),
        };
    }

    public async Task<SwitchTripResponse> SwitchTripAsync(
        Guid bookingId,
        Guid studentId,
        SwitchTripRequest request,
        CancellationToken ct = default)
    {
        var now = _timeProvider.GetUtcNow().ToUniversalTime();

        if (request.TargetTripId == Guid.Empty)
        {
            throw new AppException(ErrorCodes.ValidationError, "targetTripId là bắt buộc.");
        }

        var booking = await _repository.FindBookingWithTripAsync(bookingId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy vé yêu cầu.");

        if (booking.StudentId != studentId)
        {
            throw new AppException(ErrorCodes.ForbiddenRole, "Bạn không có quyền đổi vé của sinh viên khác.");
        }

        var student = await _repository.FindUserByIdAsync(studentId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy tài khoản sinh viên.");

        if (student.BookingBannedUntil.HasValue && student.BookingBannedUntil.Value > now)
        {
            throw new AppException(ErrorCodes.BookingBanned);
        }

        if (booking.Status is not (BookingStatus.CONFIRMED or BookingStatus.WAITLISTED))
        {
            throw new AppException(ErrorCodes.InvalidStateTransition, "Chỉ có thể đổi chuyến với vé đang CONFIRMED hoặc WAITLISTED.");
        }

        if (request.TargetTripId == booking.TripId)
        {
            throw new AppException(ErrorCodes.ValidationError, "Chuyến muốn đổi sang phải khác chuyến hiện tại.");
        }

        var target = await _repository.FindTripByIdAsync(request.TargetTripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến muốn đổi sang.");

        // BR-10: chỉ đổi trong cùng (serviceDate, slotKey, direction).
        if (target.ServiceDate != booking.ServiceDate
            || target.SlotKey != booking.SlotKey
            || target.Direction != booking.Direction)
        {
            throw new AppException(ErrorCodes.ValidationError, "Chuyến muốn đổi sang phải cùng ngày, cùng khung giờ và cùng chiều đi.");
        }

        var vnToday = DateOnly.FromDateTime(now.ToOffset(VietnamOffset).DateTime);
        var result = await _repository.TrySwitchTripAsync(
            booking.Id,
            booking.TripId,
            target.Id,
            now,
            TripLockHours,
            vnToday.AddDays(MaxAdvanceBookingDays),
            ct);

        return result.Outcome switch
        {
            SwitchTripOutcome.Switched => result.Response!,
            SwitchTripOutcome.NotFound => throw new AppException(ErrorCodes.ResourceNotFound),
            SwitchTripOutcome.InvalidState => throw new AppException(ErrorCodes.InvalidStateTransition),
            SwitchTripOutcome.SourceWindowClosed => throw new AppException(ErrorCodes.CancellationWindowClosed),
            SwitchTripOutcome.TargetWindowClosed => throw new AppException(ErrorCodes.BookingWindowClosed),
            SwitchTripOutcome.TargetFull => throw new AppException(ErrorCodes.TargetTripFull),
            _ => throw new InvalidOperationException($"Unexpected switch-trip outcome: {result.Outcome}"),
        };
    }

    public async Task<CancelBookingResponse> CancelBookingAsync(
        Guid bookingId,
        Guid studentId,
        CancellationToken ct = default)
    {
        var now = _timeProvider.GetUtcNow().ToUniversalTime();

        var booking = await _repository.FindBookingWithTripAsync(bookingId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy vé yêu cầu.");

        if (booking.StudentId != studentId)
        {
            throw new AppException(ErrorCodes.ForbiddenRole, "Bạn không có quyền hủy vé của sinh viên khác.");
        }

        if (booking.Status is not (BookingStatus.CONFIRMED or BookingStatus.WAITLISTED))
        {
            throw new AppException(ErrorCodes.InvalidStateTransition, "Chỉ có thể hủy vé đang ở trạng thái CONFIRMED hoặc WAITLISTED.");
        }

        // BR-12: Chỉ được hủy khi chuyến đang OPEN và trước giờ khởi hành ít nhất 12 giờ.
        if (booking.Trip.Status != TripStatus.OPEN || now >= booking.Trip.DepartureTime.AddHours(-TripLockHours))
        {
            throw new AppException(ErrorCodes.CancellationWindowClosed);
        }

        var result = await _repository.TryCancelBookingAsync(
            booking.Id,
            booking.TripId,
            now,
            TripLockHours,
            ct);

        return result.Outcome switch
        {
            CancelBookingOutcome.Cancelled => result.Response!,
            CancelBookingOutcome.NotFound => throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy vé yêu cầu."),
            CancelBookingOutcome.InvalidState => throw new AppException(ErrorCodes.InvalidStateTransition),
            CancelBookingOutcome.WindowClosed => throw new AppException(ErrorCodes.CancellationWindowClosed),
            _ => throw new InvalidOperationException($"Unexpected cancel outcome: {result.Outcome}"),
        };
    }
}

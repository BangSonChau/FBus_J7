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
}

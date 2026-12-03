using System.Globalization;
using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Features.Trips.Repositories;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Trips.Services;

public sealed class TripService(TripRepository repository, TimeProvider timeProvider)
{
    private const int MaxSlotKeyLength = 30;
    private const int MaxVehicleLabelLength = 50;
    private const int MaxReasonLength = 500;
    private const int MaxNotificationTitleLength = 150;
    private const int MaxNotificationMessageLength = 500;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly TripRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public Task<IReadOnlyList<TripSummaryResponse>> SearchTripsAsync(
        TripSearchQuery query,
        Guid currentUserId,
        bool includeDraft,
        CancellationToken ct = default)
    {
        var rawDate = query.Date?.Trim();
        if (!DateOnly.TryParseExact(rawDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var serviceDate))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Ngày chạy phải đúng định dạng YYYY-MM-DD.",
                new { field = "date" });
        }

        var slotKey = string.IsNullOrWhiteSpace(query.SlotKey) ? null : query.SlotKey.Trim();

        return _repository.SearchAsync(
            serviceDate,
            query.Direction,
            query.OriginStopId,
            query.DestinationStopId,
            slotKey,
            currentUserId,
            includeDraft,
            ct);
    }

    public async Task<TripSummaryResponse> CreateTripAsync(
        CreateTripRequest request,
        Guid adminUserId,
        CancellationToken ct = default)
    {
        if (request.ServiceDate is null
            || request.Direction is null
            || request.OriginStopId is null
            || request.DestinationStopId is null
            || request.DepartureTime is null
            || request.Capacity is null)
        {
            throw new AppException(ErrorCodes.ValidationError);
        }

        var slotKey = request.SlotKey?.Trim();
        if (string.IsNullOrEmpty(slotKey) || slotKey.Length > MaxSlotKeyLength)
        {
            throw new AppException(ErrorCodes.ValidationError, "Khung slot không hợp lệ.");
        }

        // BR-03: chỉ 4 ca cố định; mã tự do làm hỏng BR-09 (1 vé/slot) và BR-10 (đổi chuyến so slotKey bằng nhau).
        if (!TripSlotSchedule.IsKnown(slotKey))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Khung slot phải là SLOT_1_MORNING, SLOT_2_MORNING, SLOT_3_AFTERNOON hoặc SLOT_4_EVENING.",
                new { field = "slotKey" });
        }

        var capacity = request.Capacity.Value;
        if (capacity < 1)
        {
            throw new AppException(ErrorCodes.ValidationError, "Sức chứa phải lớn hơn hoặc bằng 1.");
        }

        var vehicleLabel = string.IsNullOrWhiteSpace(request.VehicleLabel) ? null : request.VehicleLabel.Trim();
        if (vehicleLabel is not null && vehicleLabel.Length > MaxVehicleLabelLength)
        {
            throw new AppException(ErrorCodes.ValidationError, "Nhãn xe tối đa 50 ký tự.");
        }

        var originStopId = request.OriginStopId.Value;
        var destinationStopId = request.DestinationStopId.Value;
        if (originStopId == destinationStopId)
        {
            throw new AppException(ErrorCodes.ValidationError, "Điểm xuất phát và điểm kết thúc không được trùng nhau.");
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var departureTimeUtc = request.DepartureTime.Value.ToUniversalTime();
        if (departureTimeUtc <= nowUtc)
        {
            throw new AppException(ErrorCodes.ValidationError, "Giờ khởi hành phải nằm ở tương lai.");
        }

        var stops = await _repository.FindStopsByIdsAsync([originStopId, destinationStopId], ct);
        if (!stops.TryGetValue(originStopId, out var originStop)
            || !stops.TryGetValue(destinationStopId, out var destinationStop))
        {
            throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy điểm tập kết.");
        }

        if (!originStop.IsActive || !destinationStop.IsActive)
        {
            throw new AppException(ErrorCodes.ValidationError, "Điểm tập kết hiện không hoạt động.");
        }

        var direction = request.Direction.Value;
        var validRoute = direction switch
        {
            TripDirection.TO_CAMPUS => !originStop.IsCampus && destinationStop.IsCampus,
            TripDirection.FROM_CAMPUS => originStop.IsCampus && !destinationStop.IsCampus,
            _ => false,
        };
        if (!validRoute)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Chiều di chuyển không khớp với điểm xuất phát và điểm kết thúc.");
        }

        if (!TripSlotSchedule.IsDepartureAllowed(slotKey, direction, departureTimeUtc))
        {
            var (from, to) = TripSlotSchedule.DepartureWindow(slotKey, direction);
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Giờ khởi hành chiều {direction} của {slotKey} phải trong khoảng {from:HH:mm}–{to:HH:mm} (giờ Việt Nam).",
                new { field = "departureTime" });
        }

        var serviceDate = request.ServiceDate.Value;
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = GenerateTripCode(serviceDate),
            ServiceDate = serviceDate,
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = originStop.Id,
            DestinationStopId = destinationStop.Id,
            DepartureTime = departureTimeUtc,
            Capacity = capacity,
            AvailableSeats = capacity,
            NextQueueSeq = 1,
            VehicleLabel = vehicleLabel,
            Status = TripStatus.OPEN,
            CreatedBy = adminUserId,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };

        _repository.Add(trip);
        await _repository.SaveChangesAsync(ct);

        return new TripSummaryResponse(
            trip.Id,
            trip.TripCode,
            trip.ServiceDate,
            trip.SlotKey,
            trip.Direction,
            new TripStopDto(originStop.Id, originStop.Code, originStop.Name),
            new TripStopDto(destinationStop.Id, destinationStop.Code, destinationStop.Name),
            trip.DepartureTime,
            trip.VehicleLabel,
            trip.Capacity,
            trip.AvailableSeats,
            0,
            trip.Status,
            null);
    }

    public async Task<TripSummaryResponse> RescheduleTripAsync(
        Guid tripId,
        RescheduleTripRequest request,
        CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > MaxReasonLength)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Lý do đổi giờ bắt buộc và tối đa {MaxReasonLength} ký tự.",
                new { field = "reason" });
        }

        if (request.DepartureTime is null)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Giờ khởi hành mới không được để trống.",
                new { field = "departureTime" });
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var newDepartureUtc = request.DepartureTime.Value.ToUniversalTime();
        if (newDepartureUtc <= nowUtc)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Giờ khởi hành mới phải nằm ở tương lai.",
                new { field = "departureTime" });
        }

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        if (trip.Status is TripStatus.COMPLETED or TripStatus.CANCELLED)
        {
            throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Không thể đổi giờ chuyến đã hoàn tất hoặc đã hủy.");
        }

        var newLocalDate = DateOnly.FromDateTime(newDepartureUtc.ToOffset(VietnamOffset).DateTime);
        if (newLocalDate != trip.ServiceDate)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Giờ khởi hành mới phải thuộc đúng ngày chạy của chuyến (theo giờ Việt Nam).",
                new { field = "departureTime" });
        }

        if (!TripSlotSchedule.IsDepartureAllowed(trip.SlotKey, trip.Direction, newDepartureUtc))
        {
            var (from, to) = TripSlotSchedule.DepartureWindow(trip.SlotKey, trip.Direction);
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Giờ khởi hành chiều {trip.Direction} của {trip.SlotKey} phải trong khoảng {from:HH:mm}–{to:HH:mm} (giờ Việt Nam).",
                new { field = "departureTime" });
        }

        var oldDepartureLocal = trip.DepartureTime.ToOffset(VietnamOffset);
        var newDepartureLocal = newDepartureUtc.ToOffset(VietnamOffset);

        // Không tự mở lại chuyến đã LOCKED; chỉ đặt lại ReminderSentAt để worker nhắc theo giờ mới.
        trip.DepartureTime = newDepartureUtc;
        trip.ReminderSentAt = null;
        trip.UpdatedAt = nowUtc;

        var activeBookings = await _repository.FindActiveBookingsByTripIdAsync(trip.Id, ct);
        if (activeBookings.Count > 0)
        {
            var title = TruncateText($"Chuyến {trip.TripCode} đổi giờ khởi hành", MaxNotificationTitleLength);
            var prefix = $"Chuyến {trip.TripCode} đổi giờ khởi hành từ {oldDepartureLocal:HH:mm dd/MM/yyyy} "
                         + $"sang {newDepartureLocal:HH:mm dd/MM/yyyy}. Lý do: ";
            var message = BuildNotificationMessage(prefix, reason);

            var notifications = activeBookings.Select(b => new Notification
            {
                Id = Guid.NewGuid(),
                UserId = b.StudentId,
                Type = NotificationType.TRIP_RESCHEDULED,
                Title = title,
                Message = message,
                RelatedTripId = trip.Id,
                RelatedBookingId = b.Id,
                IsRead = false,
                CreatedAt = nowUtc,
            });
            _repository.AddNotifications(notifications);
        }

        await _repository.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var waitlistCount = activeBookings.Count(b => b.Status == BookingStatus.WAITLISTED);

        return new TripSummaryResponse(
            trip.Id,
            trip.TripCode,
            trip.ServiceDate,
            trip.SlotKey,
            trip.Direction,
            new TripStopDto(trip.OriginStop.Id, trip.OriginStop.Code, trip.OriginStop.Name),
            new TripStopDto(trip.DestinationStop.Id, trip.DestinationStop.Code, trip.DestinationStop.Name),
            trip.DepartureTime,
            trip.VehicleLabel,
            trip.Capacity,
            trip.AvailableSeats,
            waitlistCount,
            trip.Status,
            null);
    }

    public async Task<TripSummaryResponse> CancelTripAsync(
        Guid tripId,
        CancelTripRequest request,
        CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > MaxReasonLength)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Lý do hủy chuyến bắt buộc và tối đa {MaxReasonLength} ký tự.",
                new { field = "reason" });
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        if (trip.Status is not (TripStatus.OPEN or TripStatus.LOCKED or TripStatus.BOARDING))
        {
            throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Chỉ có thể hủy chuyến đang mở, đã chốt danh sách hoặc đang đón khách.");
        }

        trip.Status = TripStatus.CANCELLED;
        trip.UpdatedAt = nowUtc;

        var activeBookings = await _repository.FindActiveBookingsByTripIdAsync(trip.Id, ct);
        if (activeBookings.Count > 0)
        {
            var departureLocal = trip.DepartureTime.ToOffset(VietnamOffset);
            var title = TruncateText($"Chuyến {trip.TripCode} đã bị hủy", MaxNotificationTitleLength);
            var prefix = $"Chuyến {trip.TripCode} khởi hành lúc {departureLocal:HH:mm dd/MM/yyyy} đã bị hủy. Lý do: ";
            var message = BuildNotificationMessage(prefix, reason);

            var notifications = new List<Notification>(activeBookings.Count);
            foreach (var booking in activeBookings)
            {
                booking.Status = BookingStatus.CANCELLED;
                booking.CancelledAt = nowUtc;
                booking.UpdatedAt = nowUtc;

                notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(),
                    UserId = booking.StudentId,
                    Type = NotificationType.TRIP_CANCELLED,
                    Title = title,
                    Message = message,
                    RelatedTripId = trip.Id,
                    RelatedBookingId = booking.Id,
                    IsRead = false,
                    CreatedAt = nowUtc,
                });
            }

            _repository.AddNotifications(notifications);
        }

        await _repository.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new TripSummaryResponse(
            trip.Id,
            trip.TripCode,
            trip.ServiceDate,
            trip.SlotKey,
            trip.Direction,
            new TripStopDto(trip.OriginStop.Id, trip.OriginStop.Code, trip.OriginStop.Name),
            new TripStopDto(trip.DestinationStop.Id, trip.DestinationStop.Code, trip.DestinationStop.Name),
            trip.DepartureTime,
            trip.VehicleLabel,
            trip.Capacity,
            trip.AvailableSeats,
            0,
            trip.Status,
            null);
    }

    private static string BuildNotificationMessage(string prefix, string reason)
    {
        var full = prefix + reason;
        if (full.Length <= MaxNotificationMessageLength)
        {
            return full;
        }

        var maxReasonLen = MaxNotificationMessageLength - prefix.Length - 3;
        if (maxReasonLen <= 0)
        {
            return prefix[..Math.Min(prefix.Length, MaxNotificationMessageLength)];
        }

        return prefix + reason[..maxReasonLen] + "...";
    }

    private static string TruncateText(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string GenerateTripCode(DateOnly serviceDate) =>
        $"FB-{serviceDate:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
}

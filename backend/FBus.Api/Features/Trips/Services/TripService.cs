using System.Globalization;
using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Features.Trips.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Trips.Services;

public sealed class TripService(TripRepository repository, TimeProvider timeProvider)
{
    private const int TripLockHours = 12;
    private const int MaxSlotKeyLength = 30;
    private const int MaxVehicleLabelLength = 80;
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
        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var validated = await ValidateTripUpsertAsync(request, nowUtc, excludeTripId: null, ct);

        if (request.PublishNow && nowUtc >= validated.DepartureTimeUtc.AddHours(-TripLockHours))
        {
            throw new AppException(
                ErrorCodes.BookingWindowClosed,
                "Không thể công bố ngay chuyến đã vào trong khoảng 12 giờ trước giờ khởi hành.");
        }

        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = GenerateTripCode(validated.ServiceDate),
            ServiceDate = validated.ServiceDate,
            SlotKey = validated.SlotKey,
            Direction = validated.Direction,
            OriginStopId = validated.OriginStop.Id,
            DestinationStopId = validated.DestinationStop.Id,
            DepartureTime = validated.DepartureTimeUtc,
            Capacity = validated.Capacity,
            AvailableSeats = validated.Capacity,
            NextQueueSeq = 1,
            VehicleId = validated.Vehicle.Id,
            VehicleLabel = validated.VehicleLabel,
            Status = request.PublishNow ? TripStatus.OPEN : TripStatus.DRAFT,
            CreatedBy = adminUserId,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };

        _repository.Add(trip);
        await SaveWithVehicleConflictHandlingAsync(ct);

        return ToSummaryResponse(trip, validated.OriginStop, validated.DestinationStop, validated.Vehicle, 0);
    }

    public async Task<TripSummaryResponse> UpdateDraftTripAsync(
        Guid tripId,
        CreateTripRequest request,
        CancellationToken ct = default)
    {
        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        if (trip.Status != TripStatus.DRAFT)
        {
            throw new AppException(ErrorCodes.InvalidStateTransition, "Chỉ có thể sửa toàn bộ thông tin khi chuyến ở trạng thái DRAFT.");
        }

        var validated = await ValidateTripUpsertAsync(request, nowUtc, excludeTripId: trip.Id, ct);

        trip.ServiceDate = validated.ServiceDate;
        trip.SlotKey = validated.SlotKey;
        trip.Direction = validated.Direction;
        trip.OriginStopId = validated.OriginStop.Id;
        trip.DestinationStopId = validated.DestinationStop.Id;
        trip.DepartureTime = validated.DepartureTimeUtc;
        trip.Capacity = validated.Capacity;
        trip.AvailableSeats = validated.Capacity;
        trip.VehicleId = validated.Vehicle.Id;
        trip.VehicleLabel = validated.VehicleLabel;
        trip.UpdatedAt = nowUtc;

        await SaveWithVehicleConflictHandlingAsync(ct);
        await tx.CommitAsync(ct);

        return ToSummaryResponse(trip, validated.OriginStop, validated.DestinationStop, validated.Vehicle, 0);
    }

    public async Task DeleteDraftTripAsync(Guid tripId, CancellationToken ct = default)
    {
        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        if (trip.Status != TripStatus.DRAFT)
        {
            throw new AppException(ErrorCodes.InvalidStateTransition, "Chỉ có thể xóa chuyến ở trạng thái DRAFT.");
        }

        _repository.Remove(trip);
        await _repository.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<TripSummaryResponse> PublishTripAsync(Guid tripId, CancellationToken ct = default)
    {
        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        if (trip.Status != TripStatus.DRAFT)
        {
            throw new AppException(ErrorCodes.InvalidStateTransition, "Chỉ có thể công bố chuyến ở trạng thái DRAFT.");
        }

        if (nowUtc >= trip.DepartureTime.AddHours(-TripLockHours))
        {
            throw new AppException(ErrorCodes.BookingWindowClosed, "Chuyến đã vào trong khoảng 12 giờ trước giờ khởi hành.");
        }

        if (!trip.OriginStop.IsActive || !trip.DestinationStop.IsActive)
        {
            throw new AppException(ErrorCodes.ValidationError, "Điểm tập kết của chuyến hiện không hoạt động.");
        }

        if (trip.Vehicle is null || !trip.Vehicle.IsActive)
        {
            throw new AppException(ErrorCodes.ValidationError, "Xe của chuyến hiện không hoạt động.");
        }

        trip.Status = TripStatus.OPEN;
        trip.UpdatedAt = nowUtc;

        await _repository.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToSummaryResponse(trip, trip.OriginStop, trip.DestinationStop, trip.Vehicle, 0);
    }

    public async Task<PublishDayResponse> PublishDayAsync(PublishDayRequest request, CancellationToken ct = default)
    {
        if (request.ServiceDate is null)
        {
            throw new AppException(ErrorCodes.ValidationError, "Thiếu ngày chạy (serviceDate).", new { field = "serviceDate" });
        }

        var serviceDate = request.ServiceDate.Value;
        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var drafts = await _repository.FindDraftTripsByDateForUpdateAsync(serviceDate, ct);
        if (drafts.Count == 0)
        {
            await tx.CommitAsync(ct);
            return new PublishDayResponse(serviceDate, 0, []);
        }

        var failures = new List<PublishFailureDto>();
        foreach (var trip in drafts)
        {
            if (nowUtc >= trip.DepartureTime.AddHours(-TripLockHours))
            {
                failures.Add(new PublishFailureDto(trip.TripCode, "WINDOW_CLOSED"));
            }

            if (!trip.OriginStop.IsActive || !trip.DestinationStop.IsActive)
            {
                failures.Add(new PublishFailureDto(trip.TripCode, "STOP_INACTIVE"));
            }

            if (trip.Vehicle is null || !trip.Vehicle.IsActive)
            {
                failures.Add(new PublishFailureDto(trip.TripCode, "VEHICLE_INACTIVE"));
            }
        }

        if (failures.Count > 0)
        {
            var hasWindowClosed = failures.Any(f => f.Reason == "WINDOW_CLOSED");
            var code = hasWindowClosed ? ErrorCodes.BookingWindowClosed : ErrorCodes.ValidationError;
            var message = hasWindowClosed
                ? "Có chuyến đã quá mốc chốt danh sách 12 giờ trước giờ khởi hành."
                : "Có chuyến có trạm hoặc xe đang tạm ngưng hoạt động.";
            throw new AppException(code, message, new { failures });
        }

        foreach (var trip in drafts)
        {
            trip.Status = TripStatus.OPEN;
            trip.UpdatedAt = nowUtc;
        }

        await _repository.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var responses = drafts
            .Select(t => ToSummaryResponse(t, t.OriginStop, t.DestinationStop, t.Vehicle, 0))
            .ToList();

        return new PublishDayResponse(serviceDate, responses.Count, responses);
    }

    private async Task<ValidatedTripUpsert> ValidateTripUpsertAsync(
        CreateTripRequest request,
        DateTimeOffset nowUtc,
        Guid? excludeTripId,
        CancellationToken ct)
    {
        if (request.ServiceDate is null
            || request.Direction is null
            || request.OriginStopId is null
            || request.DestinationStopId is null
            || request.DepartureTime is null
            || request.VehicleId is null)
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

        if (request.Capacity is < 1)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Sức chứa phải lớn hơn hoặc bằng 1.",
                new { field = "capacity" });
        }

        var originStopId = request.OriginStopId.Value;
        var destinationStopId = request.DestinationStopId.Value;
        if (originStopId == destinationStopId)
        {
            throw new AppException(ErrorCodes.ValidationError, "Điểm xuất phát và điểm kết thúc không được trùng nhau.");
        }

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

        var vehicle = await _repository.FindVehicleByIdAsync(request.VehicleId.Value, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy xe.");

        if (!vehicle.IsActive)
        {
            throw new AppException(ErrorCodes.ValidationError, "Xe hiện không hoạt động.", new { field = "vehicleId" });
        }

        var nonCampusStopId = direction == TripDirection.TO_CAMPUS ? originStop.Id : destinationStop.Id;
        if (vehicle.AssignedStopId.HasValue && vehicle.AssignedStopId.Value != nonCampusStopId)
        {
            throw new AppException(ErrorCodes.ValidationError, "Xe không thuộc trạm ngoài trường của tuyến này.", new { field = "vehicleId" });
        }

        var capacity = request.Capacity ?? vehicle.Capacity;
        if (capacity < 1 || capacity > vehicle.Capacity)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Sức chứa phải trong khoảng 1–{vehicle.Capacity} ghế của xe đã chọn.",
                new { field = "capacity" });
        }

        var vehicleLabel = string.IsNullOrWhiteSpace(request.VehicleLabel)
            ? $"{vehicle.Name} ({vehicle.LicensePlate})"
            : request.VehicleLabel.Trim();
        if (vehicleLabel.Length > MaxVehicleLabelLength)
        {
            throw new AppException(ErrorCodes.ValidationError, $"Nhãn xe tối đa {MaxVehicleLabelLength} ký tự.");
        }

        var serviceDate = request.ServiceDate.Value;
        var hasConflict = await _repository.HasActiveVehicleConflictAsync(
            serviceDate, slotKey, direction, vehicle.Id, excludeTripId, ct);
        if (hasConflict)
        {
            throw new AppException(ErrorCodes.VehicleConflict);
        }

        return new ValidatedTripUpsert(
            serviceDate,
            slotKey,
            direction,
            originStop,
            destinationStop,
            departureTimeUtc,
            vehicle,
            capacity,
            vehicleLabel);
    }

    private async Task SaveWithVehicleConflictHandlingAsync(CancellationToken ct)
    {
        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx
                                           && pgEx.SqlState == PostgresErrorCodes.UniqueViolation
                                           && pgEx.ConstraintName == "ux_trips_active_slot_vehicle")
        {
            throw new AppException(ErrorCodes.VehicleConflict);
        }
    }

    private sealed record ValidatedTripUpsert(
        DateOnly ServiceDate,
        string SlotKey,
        TripDirection Direction,
        Stop OriginStop,
        Stop DestinationStop,
        DateTimeOffset DepartureTimeUtc,
        Vehicle Vehicle,
        int Capacity,
        string VehicleLabel);

    private static TripSummaryResponse ToSummaryResponse(
        Trip trip,
        Stop originStop,
        Stop destinationStop,
        Vehicle? vehicle,
        int waitlistCount) =>
        new(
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
            waitlistCount,
            trip.Status,
            null,
            vehicle is not null
                ? new TripVehicleDto(vehicle.Id, vehicle.Name, vehicle.LicensePlate, vehicle.Color, vehicle.Capacity, vehicle.IsActive)
                : null);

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

        return ToSummaryResponse(trip, trip.OriginStop, trip.DestinationStop, trip.Vehicle, waitlistCount);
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

        return ToSummaryResponse(trip, trip.OriginStop, trip.DestinationStop, trip.Vehicle, 0);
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

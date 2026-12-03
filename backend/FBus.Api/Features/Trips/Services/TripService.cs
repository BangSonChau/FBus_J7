using System.Globalization;
using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Features.Trips.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Trips.Services;

public sealed class TripService(TripRepository repository, WaitlistPromoter promoter, TimeProvider timeProvider)
{
    private const int TripLockHours = 12;
    private const int MaxSlotKeyLength = 30;
    private const int MaxVehicleLabelLength = 80;
    private const int MaxReasonLength = 500;
    private const int MaxNotificationTitleLength = 150;
    private const int MaxNotificationMessageLength = 500;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly TripRepository _repository = repository;
    private readonly WaitlistPromoter _promoter = promoter;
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

    /// <summary>
    /// PATCH /admin/trips/{id} theo ma trận trạng thái của BR-18: đổi giờ và/hoặc sức chứa.
    /// OPEN: giờ mới phải còn trước T_mới - 12h; LOCKED: chỉ dời trễ hơn và vẫn LOCKED; sức chứa chỉ sửa khi OPEN.
    /// </summary>
    public async Task<TripSummaryResponse> RescheduleTripAsync(
        Guid tripId,
        RescheduleTripRequest request,
        CancellationToken ct = default)
    {
        if (request.DepartureTime is null && request.Capacity is null)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Cần ít nhất một trong hai trường: giờ khởi hành mới hoặc sức chứa mới.");
        }

        if (request.Capacity is < 1)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Sức chứa phải lớn hơn hoặc bằng 1.",
                new { field = "capacity" });
        }

        var reason = request.Reason?.Trim();
        if (reason is { Length: > MaxReasonLength })
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Lý do tối đa {MaxReasonLength} ký tự.",
                new { field = "reason" });
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        // DRAFT dùng PUT; BOARDING không đổi giờ/sức chứa; COMPLETED/CANCELLED đã khóa.
        if (trip.Status is not (TripStatus.OPEN or TripStatus.LOCKED))
        {
            throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Chỉ đổi giờ hoặc sức chứa được với chuyến đang mở hoặc đã chốt danh sách (bản nháp dùng thao tác sửa nháp).");
        }

        var oldDepartureUtc = trip.DepartureTime;
        var timeChanged = request.DepartureTime is not null
                          && request.DepartureTime.Value.ToUniversalTime() != oldDepartureUtc;
        var capacityChanged = request.Capacity is not null && request.Capacity.Value != trip.Capacity;

        if (timeChanged)
        {
            if (string.IsNullOrEmpty(reason))
            {
                throw new AppException(
                    ErrorCodes.ValidationError,
                    $"Lý do đổi giờ bắt buộc và tối đa {MaxReasonLength} ký tự.",
                    new { field = "reason" });
            }

            ValidateNewDeparture(trip, request.DepartureTime!.Value.ToUniversalTime(), nowUtc);
        }

        if (capacityChanged && trip.Status != TripStatus.OPEN)
        {
            throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Chuyến đã chốt danh sách, không thể sửa sức chứa.");
        }

        if (!timeChanged && !capacityChanged)
        {
            // Gửi lại đúng giá trị cũ: không đổi gì, không thông báo, không reset nhắc giờ.
            return await ToSummaryAfterChangeAsync(trip, tx, ct);
        }

        var oldDepartureLocal = oldDepartureUtc.ToOffset(VietnamOffset);
        if (capacityChanged)
        {
            await ApplyCapacityChangeAsync(trip, request.Capacity!.Value, nowUtc, ct);
        }

        if (timeChanged)
        {
            var newDepartureUtc = request.DepartureTime!.Value.ToUniversalTime();
            trip.DepartureTime = newDepartureUtc;
            trip.ReminderSentAt = null; // Không tự mở lại chuyến LOCKED; chỉ để worker nhắc theo giờ mới.
        }

        trip.UpdatedAt = nowUtc;

        if (timeChanged)
        {
            var activeBookings = await _repository.FindActiveBookingsByTripIdAsync(trip.Id, ct);
            if (activeBookings.Count > 0)
            {
                var newDepartureLocal = trip.DepartureTime.ToOffset(VietnamOffset);
                var title = TruncateText($"Chuyến {trip.TripCode} đổi giờ khởi hành", MaxNotificationTitleLength);
                var lockedNote = trip.Status == TripStatus.LOCKED
                    ? "Danh sách đã chốt nên không thể hủy vé trên hệ thống. "
                    : string.Empty;
                var prefix = $"Chuyến {trip.TripCode} đổi giờ khởi hành từ {oldDepartureLocal:HH:mm dd/MM/yyyy} "
                             + $"sang {newDepartureLocal:HH:mm dd/MM/yyyy}. {lockedNote}Lý do: ";
                var message = BuildNotificationMessage(prefix, reason!);

                _repository.AddNotifications(activeBookings.Select(b => new Notification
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
                }));
            }
        }

        await _repository.SaveChangesAsync(ct);
        return await ToSummaryAfterChangeAsync(trip, tx, ct);
    }

    private void ValidateNewDeparture(Trip trip, DateTimeOffset newDepartureUtc, DateTimeOffset nowUtc)
    {
        if (newDepartureUtc <= nowUtc)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Giờ khởi hành mới phải nằm ở tương lai.",
                new { field = "departureTime" });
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

        if (trip.Status == TripStatus.LOCKED && newDepartureUtc <= trip.DepartureTime)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Chuyến đã chốt danh sách chỉ được dời sang giờ trễ hơn (sinh viên đã bị khóa hủy vé).",
                new { field = "departureTime" });
        }

        // OPEN: giờ mới sát mốc T-12h sẽ làm sinh viên đang giữ vé bất ngờ mất quyền hủy.
        if (trip.Status == TripStatus.OPEN && nowUtc >= newDepartureUtc.AddHours(-TripLockHours))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Giờ khởi hành mới phải còn cách hiện tại hơn 12 giờ để sinh viên giữ vé vẫn có thể hủy.",
                new { field = "departureTime" });
        }
    }

    /// <summary>Đổi sức chứa chuyến OPEN: giữ bookedSeats, tăng ghế thì đẩy hàng chờ theo BR-14 nếu còn trước T-12h.</summary>
    private async Task ApplyCapacityChangeAsync(Trip trip, int newCapacity, DateTimeOffset nowUtc, CancellationToken ct)
    {
        var bookedSeats = trip.Capacity - trip.AvailableSeats;
        // D8: chuyến cũ VehicleId = null không có trần theo xe.
        var ceiling = trip.Vehicle?.Capacity;
        if (newCapacity < bookedSeats || (ceiling.HasValue && newCapacity > ceiling.Value))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                ceiling.HasValue
                    ? $"Sức chứa phải trong khoảng {bookedSeats}–{ceiling.Value} (số ghế đã giữ đến số ghế của xe)."
                    : $"Sức chứa không được nhỏ hơn số ghế đã giữ ({bookedSeats}).",
                new { field = "capacity" });
        }

        var delta = newCapacity - trip.Capacity;
        trip.Capacity = newCapacity;
        trip.UpdatedAt = nowUtc;

        if (delta < 0)
        {
            trip.AvailableSeats += delta;
            return;
        }

        await GrowSeatsAsync(trip, delta, nowUtc, ct);
    }

    /// <summary>
    /// Thêm <paramref name="seats"/> ghế: trước T-12h thì mỗi ghế đi qua BR-14 (đẩy người chờ hoặc trả ghế);
    /// từ T-12h trở đi chỉ tăng <c>AvailableSeats</c> (không còn hàng chờ, không nhận đặt chỗ mới).
    /// </summary>
    private async Task GrowSeatsAsync(Trip trip, int seats, DateTimeOffset nowUtc, CancellationToken ct)
    {
        if (trip.Status != TripStatus.OPEN || nowUtc >= trip.DepartureTime.AddHours(-TripLockHours))
        {
            trip.AvailableSeats += seats;
            return;
        }

        for (var i = 0; i < seats; i++)
        {
            await _promoter.PromoteNextEligibleWaitlistOrReleaseSeatAsync(trip, nowUtc, ct);
        }
    }

    private async Task<TripSummaryResponse> ToSummaryAfterChangeAsync(
        Trip trip,
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx,
        CancellationToken ct)
    {
        await tx.CommitAsync(ct);
        var waitlistCount = await _repository.CountWaitlistedAsync(trip.Id, ct);
        return ToSummaryResponse(trip, trip.OriginStop, trip.DestinationStop, trip.Vehicle, waitlistCount);
    }

    /// <summary>
    /// PATCH /admin/trips/{id}/vehicle (BR-04, BR-18): đổi xe cho chuyến OPEN/LOCKED/BOARDING.
    /// Chỉ chuyến OPEN trước T-12h mới đẩy hàng chờ khi có thêm ghế; LOCKED/BOARDING chỉ tăng ghế trống.
    /// </summary>
    public async Task<TripSummaryResponse> ChangeTripVehicleAsync(
        Guid tripId,
        ChangeTripVehicleRequest request,
        CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > MaxReasonLength)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Lý do đổi xe bắt buộc và tối đa {MaxReasonLength} ký tự.",
                new { field = "reason" });
        }

        if (request.VehicleId is null)
        {
            throw new AppException(ErrorCodes.ValidationError, "Thiếu xe mới (vehicleId).", new { field = "vehicleId" });
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();

        await using var tx = await _repository.BeginTransactionAsync(ct);

        var trip = await _repository.FindByIdForUpdateWithStopsAsync(tripId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

        if (trip.Status is not (TripStatus.OPEN or TripStatus.LOCKED or TripStatus.BOARDING))
        {
            throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Chỉ đổi xe được với chuyến đang mở, đã chốt hoặc đang đón khách (bản nháp dùng thao tác sửa nháp).");
        }

        var newVehicle = await _repository.FindVehicleByIdAsync(request.VehicleId.Value, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy xe.");

        if (trip.VehicleId == newVehicle.Id)
        {
            throw new AppException(ErrorCodes.ValidationError, "Xe mới trùng với xe hiện tại.", new { field = "vehicleId" });
        }

        if (!newVehicle.IsActive)
        {
            throw new AppException(ErrorCodes.ValidationError, "Xe hiện không hoạt động.", new { field = "vehicleId" });
        }

        var nonCampusStopId = trip.Direction == TripDirection.TO_CAMPUS ? trip.OriginStopId : trip.DestinationStopId;
        if (newVehicle.AssignedStopId.HasValue && newVehicle.AssignedStopId.Value != nonCampusStopId)
        {
            throw new AppException(ErrorCodes.ValidationError, "Xe không thuộc trạm ngoài trường của tuyến này.", new { field = "vehicleId" });
        }

        var bookedSeats = trip.Capacity - trip.AvailableSeats;
        if (newVehicle.Capacity < bookedSeats)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"Xe mới chỉ có {newVehicle.Capacity} ghế, ít hơn số ghế đã giữ ({bookedSeats}).",
                new { field = "vehicleId" });
        }

        if (await _repository.HasActiveVehicleConflictAsync(
                trip.ServiceDate, trip.SlotKey, trip.Direction, newVehicle.Id, trip.Id, ct))
        {
            throw new AppException(ErrorCodes.VehicleConflict);
        }

        var oldLabel = trip.VehicleLabel ?? "chưa gán xe";
        var delta = newVehicle.Capacity - trip.Capacity;
        trip.VehicleId = newVehicle.Id;
        trip.Vehicle = newVehicle;
        trip.VehicleLabel = $"{newVehicle.Name} ({newVehicle.LicensePlate})";
        trip.Capacity = newVehicle.Capacity;
        trip.UpdatedAt = nowUtc;

        if (delta < 0)
        {
            trip.AvailableSeats += delta; // = newCapacity - bookedSeats, không âm nhờ kiểm tra ở trên.
        }
        else if (delta > 0)
        {
            await GrowSeatsAsync(trip, delta, nowUtc, ct);
        }

        var activeBookings = await _repository.FindActiveBookingsByTripIdAsync(trip.Id, ct);
        if (activeBookings.Count > 0)
        {
            var title = TruncateText($"Chuyến {trip.TripCode} đổi xe", MaxNotificationTitleLength);
            var prefix = $"Chuyến {trip.TripCode} đổi từ {oldLabel} sang xe {newVehicle.Name}, "
                         + $"biển số {newVehicle.LicensePlate}, màu {newVehicle.Color}. Lý do: ";
            var message = BuildNotificationMessage(prefix, reason);
            _repository.AddNotifications(activeBookings.Select(b => new Notification
            {
                Id = Guid.NewGuid(),
                UserId = b.StudentId,
                Type = NotificationType.TRIP_VEHICLE_CHANGED,
                Title = title,
                Message = message,
                RelatedTripId = trip.Id,
                RelatedBookingId = b.Id,
                IsRead = false,
                CreatedAt = nowUtc,
            }));
        }

        await SaveWithVehicleConflictHandlingAsync(ct);
        return await ToSummaryAfterChangeAsync(trip, tx, ct);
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

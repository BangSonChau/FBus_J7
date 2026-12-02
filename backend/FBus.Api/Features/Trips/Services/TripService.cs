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

    private readonly TripRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public Task<IReadOnlyList<TripSummaryResponse>> SearchTripsAsync(
        TripSearchQuery query,
        Guid currentUserId,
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

    private static string GenerateTripCode(DateOnly serviceDate) =>
        $"FB-{serviceDate:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
}

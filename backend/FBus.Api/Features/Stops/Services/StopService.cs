using FBus.Api.Common;
using FBus.Api.Features.Stops.Dtos;
using FBus.Api.Features.Stops.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Stops.Services;

public sealed class StopService(StopRepository repository, TimeProvider timeProvider)
{
    private const int MaxNotificationTitleLength = 150;
    private const int MaxNotificationMessageLength = 500;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    // Chuyến chưa kết thúc: chặn tắt trạm. LOCKED/BOARDING: chặn sửa tên/địa chỉ (sát giờ đón).
    private static readonly TripStatus[] UnfinishedStatuses =
        [TripStatus.DRAFT, TripStatus.OPEN, TripStatus.LOCKED, TripStatus.BOARDING];
    private static readonly TripStatus[] NearDepartureStatuses = [TripStatus.LOCKED, TripStatus.BOARDING];

    private const int MaxCodeLength = 30;
    private const int MaxNameLength = 150;
    private const int MaxAddressLength = 255;

    private readonly StopRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<IReadOnlyList<StopResponse>> GetStopsAsync(
        bool includeInactive,
        UserRole callerRole,
        CancellationToken ct = default)
    {
        var effectiveIncludeInactive = includeInactive && callerRole == UserRole.ADMIN;
        var stops = await _repository.GetStopsAsync(effectiveIncludeInactive, ct);

        // Số chuyến (kể cả DRAFT) chỉ Admin được thấy để không lộ bản nháp.
        if (callerRole != UserRole.ADMIN)
        {
            return stops.Select(s => ToResponse(s, null)).ToList();
        }

        var counts = await _repository.CountTripsPerStopAsync(UnfinishedStatuses, ct);
        return stops.Select(s => ToResponse(s, counts.GetValueOrDefault(s.Id))).ToList();
    }

    public async Task<StopResponse> CreateStopAsync(CreateStopRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            throw new AppException(ErrorCodes.ValidationError);
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var trimmedName = request.Name.Trim();
        var normalizedAddress = NormalizeAddress(request.Address);

        if (normalizedCode.Length > MaxCodeLength
            || trimmedName.Length > MaxNameLength
            || (normalizedAddress is not null && normalizedAddress.Length > MaxAddressLength))
        {
            throw new AppException(ErrorCodes.ValidationError);
        }

        if (await _repository.ExistsByCodeAsync(normalizedCode, ct))
        {
            throw new AppException(ErrorCodes.ValidationError, "Mã trạm đã tồn tại.");
        }

        var coords = ValidateCoordinates(request.Latitude, request.Longitude);

        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            Name = trimmedName,
            Address = normalizedAddress,
            IsCampus = request.IsCampus,
            IsActive = true,
            Latitude = coords?.Latitude,
            Longitude = coords?.Longitude,
        };

        _repository.Add(stop);
        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new AppException(ErrorCodes.ValidationError, "Mã trạm đã tồn tại.");
        }

        return ToResponse(stop, 0);
    }

    public async Task<StopResponse> UpdateStopAsync(
        Guid stopId,
        UpdateStopRequest request,
        CancellationToken ct = default)
    {
        var stop = await _repository.FindByIdAsync(stopId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound);

        string? newName = null;
        if (request.Name is not null)
        {
            newName = request.Name.Trim();
            if (newName.Length == 0 || newName.Length > MaxNameLength)
            {
                throw new AppException(ErrorCodes.ValidationError);
            }
        }

        string? newAddress = null;
        if (request.Address is not null)
        {
            var trimmedAddress = request.Address.Trim();
            if (trimmedAddress.Length > MaxAddressLength)
            {
                throw new AppException(ErrorCodes.ValidationError);
            }

            newAddress = trimmedAddress.Length == 0 ? null : trimmedAddress;
        }

        var coords = ValidateCoordinates(request.Latitude, request.Longitude);
        var coordsChanged = coords is not null
                            && (stop.Latitude != coords.Value.Latitude || stop.Longitude != coords.Value.Longitude);

        var infoChanged = (newName is not null && newName != stop.Name)
                          || (request.Address is not null && newAddress != stop.Address);
        var disabling = request.IsActive == false && stop.IsActive;

        // BR-04: không tắt trạm campus hoặc trạm còn chuyến chưa kết thúc.
        if (disabling)
        {
            if (stop.IsCampus)
            {
                throw new AppException(ErrorCodes.InvalidStateTransition, "Không thể tắt trạm cơ sở ĐH FPT.");
            }

            if (await _repository.CountTripsByStopAsync(stop.Id, UnfinishedStatuses, ct) > 0)
            {
                throw new AppException(
                    ErrorCodes.InvalidStateTransition,
                    "Trạm còn chuyến chưa kết thúc (bản nháp, đang mở, đã chốt hoặc đang đón), không thể tắt.");
            }
        }

        // BR-18: chuyến LOCKED/BOARDING đã khóa hủy vé, đổi điểm đón lúc này gây NO_SHOW oan.
        if (infoChanged && await _repository.CountTripsByStopAsync(stop.Id, NearDepartureStatuses, ct) > 0)
        {
            throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Trạm đang có chuyến sắp chạy (đã chốt hoặc đang đón), không thể sửa thông tin điểm đón.");
        }

        if (newName is not null)
        {
            stop.Name = newName;
        }

        if (request.Address is not null)
        {
            stop.Address = newAddress;
        }

        if (request.IsActive.HasValue)
        {
            stop.IsActive = request.IsActive.Value;
        }

        if (coords is not null)
        {
            stop.Latitude = coords.Value.Latitude;
            stop.Longitude = coords.Value.Longitude;
        }

        // Xóa tuyến cũ khi tọa độ đổi để không dùng duration lỗi thời; cùng transaction SaveChangesAsync.
        // Trạm trường là điểm cuối của mọi tuyến nên trường đổi tọa độ thì xóa hết, trạm khác chỉ xóa tuyến của nó (BR-28).
        if (coordsChanged)
        {
            if (stop.IsCampus)
            {
                await _repository.DeleteAllRoutesAsync(ct);
            }
            else
            {
                await _repository.DeleteRouteAsync(stop.Id, ct);
            }
        }

        // shortcut: kiểm tra rồi ghi không khóa dòng, một chuyến mới tạo/chốt xen giữa vẫn lọt; nâng lên FOR UPDATE nếu thành vấn đề.
        if (infoChanged)
        {
            await NotifyStopInfoUpdatedAsync(stop, ct);
        }

        await _repository.SaveChangesAsync(ct);
        var unfinished = await _repository.CountTripsByStopAsync(stop.Id, UnfinishedStatuses, ct);
        return ToResponse(stop, unfinished);
    }

    private async Task NotifyStopInfoUpdatedAsync(Stop stop, CancellationToken ct)
    {
        var bookings = await _repository.FindActiveBookingsOnOpenTripsAsync(stop.Id, ct);
        if (bookings.Count == 0)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        var place = string.IsNullOrEmpty(stop.Address) ? stop.Name : $"{stop.Name} ({stop.Address})";
        _repository.AddNotifications(bookings.Select(b =>
        {
            var departure = b.Trip.DepartureTime.ToOffset(VietnamOffset);
            var message = $"Thông tin điểm đón của chuyến {b.Trip.TripCode} (khởi hành {departure:HH:mm dd/MM/yyyy}) đã cập nhật: {place}.";
            return new Notification
            {
                Id = Guid.NewGuid(),
                UserId = b.StudentId,
                Type = NotificationType.STOP_INFO_UPDATED,
                Title = Truncate($"Điểm đón chuyến {b.Trip.TripCode} đã cập nhật", MaxNotificationTitleLength),
                Message = Truncate(message, MaxNotificationMessageLength),
                RelatedTripId = b.TripId,
                RelatedBookingId = b.Id,
                IsRead = false,
                CreatedAt = now,
            };
        }));
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string? NormalizeAddress(string? rawAddress)
    {
        if (string.IsNullOrWhiteSpace(rawAddress))
        {
            return null;
        }

        return rawAddress.Trim();
    }

    private static (double Latitude, double Longitude)? ValidateCoordinates(double? latitude, double? longitude)
    {
        if (latitude is null && longitude is null)
        {
            return null;
        }

        if (latitude is null || longitude is null)
        {
            throw new AppException(ErrorCodes.ValidationError, "Phải cung cấp đồng thời cả vĩ độ và kinh độ.");
        }

        var lat = latitude.Value;
        var lng = longitude.Value;
        if (!double.IsFinite(lat) || lat < -90 || lat > 90 || !double.IsFinite(lng) || lng < -180 || lng > 180)
        {
            throw new AppException(ErrorCodes.ValidationError, "Tọa độ không hợp lệ (vĩ độ [-90, 90], kinh độ [-180, 180]).");
        }

        return (lat, lng);
    }

    private static StopResponse ToResponse(Stop stop, int? activeTripCount) =>
        new(stop.Id, stop.Code, stop.Name, stop.Address, stop.IsCampus, stop.IsActive, activeTripCount, stop.Latitude, stop.Longitude);
}

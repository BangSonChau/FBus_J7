using FBus.Api.Common;
using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Features.Vehicles.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Vehicles.Services;

public sealed class VehicleService(VehicleRepository repository, TimeProvider timeProvider)
{
    private const int MaxNameLength = 50;
    private const int MaxLicensePlateLength = 20;
    private const int MaxColorLength = 30;
    private const decimal MaxFuelConsumptionLitersPer100Km = 100m;
    private const decimal MaxAverageSpeedKmh = 150m;

    private readonly VehicleRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public Task<IReadOnlyList<VehicleResponse>> GetVehiclesAsync(
        VehicleQuery query,
        CancellationToken ct = default)
    {
        var trimmedSlotKey = string.IsNullOrWhiteSpace(query.SlotKey) ? null : query.SlotKey.Trim();
        var hasServiceDate = query.ServiceDate.HasValue;
        var hasSlotKey = trimmedSlotKey is not null;
        var hasDirection = query.Direction.HasValue;

        if ((hasServiceDate || hasSlotKey || hasDirection)
            && !(hasServiceDate && hasSlotKey && hasDirection))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Phải truyền đủ cả serviceDate, slotKey và direction khi lọc xe rảnh theo chuyến.");
        }

        return _repository.GetVehiclesAsync(
            query.StopId,
            query.IncludeBackup,
            query.OnlyActive,
            query.ServiceDate,
            trimmedSlotKey,
            query.Direction,
            ct);
    }

    public async Task<VehicleResponse> CreateVehicleAsync(
        CreateVehicleRequest request,
        CancellationToken ct = default)
    {
        var name = ValidateRequiredText(request.Name, MaxNameLength, "name", "Tên xe không hợp lệ.");
        var licensePlate = NormalizeLicensePlate(request.LicensePlate);
        var color = ValidateRequiredText(request.Color, MaxColorLength, "color", "Màu xe không hợp lệ.");
        var capacity = ValidateCapacity(request.Capacity);
        var fuelConsumption = ValidateOptionalRange(
            request.FuelConsumptionLitersPer100Km, MaxFuelConsumptionLitersPer100Km, "fuelConsumptionLitersPer100Km", "Mức tiêu hao nhiên liệu", "lít/100 km");
        var averageSpeed = ValidateOptionalRange(
            request.AverageSpeedKmh, MaxAverageSpeedKmh, "averageSpeedKmh", "Vận tốc trung bình", "km/h");

        Stop? assignedStop = null;
        if (request.AssignedStopId.HasValue)
        {
            assignedStop = await ValidateStationStopAsync(request.AssignedStopId.Value, ct);
        }

        if (await _repository.ExistsByLicensePlateAsync(licensePlate, excludeVehicleId: null, ct))
        {
            throw new AppException(ErrorCodes.ValidationError, "Biển số xe đã tồn tại.", new { field = "licensePlate" });
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var vehicle = new Vehicle
        {
            Id = Guid.NewGuid(),
            Name = name,
            LicensePlate = licensePlate,
            Color = color,
            Capacity = capacity,
            AssignedStopId = assignedStop?.Id,
            IsActive = true,
            FuelConsumptionLitersPer100Km = fuelConsumption,
            AverageSpeedKmh = averageSpeed,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };

        _repository.Add(vehicle);
        await SaveWithUniquePlateGuardAsync(ct);

        return ToResponse(vehicle, assignedStop, activeTripCount: 0);
    }

    public async Task<VehicleResponse> UpdateVehicleAsync(
        Guid vehicleId,
        UpdateVehicleRequest request,
        CancellationToken ct = default)
    {
        var vehicle = await _repository.FindByIdForUpdateAsync(vehicleId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy xe.");

        var stats = await _repository.GetTripGuardStatsAsync(vehicleId, ct);

        if (request.Name is not null)
        {
            vehicle.Name = ValidateRequiredText(request.Name, MaxNameLength, "name", "Tên xe không hợp lệ.");
        }

        if (request.LicensePlate is not null)
        {
            var normalizedPlate = NormalizeLicensePlate(request.LicensePlate);
            if (!string.Equals(normalizedPlate, vehicle.LicensePlate, StringComparison.Ordinal))
            {
                if (stats.HasLockedOrBoardingTrips)
                {
                    throw new AppException(
                        ErrorCodes.InvalidStateTransition,
                        "Không thể đổi biển số khi xe đang chạy chuyến LOCKED hoặc BOARDING.");
                }

                if (await _repository.ExistsByLicensePlateAsync(normalizedPlate, vehicle.Id, ct))
                {
                    throw new AppException(ErrorCodes.ValidationError, "Biển số xe đã tồn tại.", new { field = "licensePlate" });
                }

                vehicle.LicensePlate = normalizedPlate;
            }
        }

        if (request.Color is not null)
        {
            var color = ValidateRequiredText(request.Color, MaxColorLength, "color", "Màu xe không hợp lệ.");
            if (!string.Equals(color, vehicle.Color, StringComparison.Ordinal))
            {
                if (stats.HasLockedOrBoardingTrips)
                {
                    throw new AppException(
                        ErrorCodes.InvalidStateTransition,
                        "Không thể đổi màu xe khi xe đang chạy chuyến LOCKED hoặc BOARDING.");
                }

                vehicle.Color = color;
            }
        }

        if (request.Capacity.HasValue)
        {
            var newCapacity = ValidateCapacity(request.Capacity);
            if (newCapacity < stats.MaxBookedSeats || newCapacity < stats.MaxDraftCapacity)
            {
                throw new AppException(
                    ErrorCodes.ValidationError,
                    "Số ghế mới không được nhỏ hơn số ghế đã giữ hoặc sức chứa bản nháp hiện có.",
                    new { field = "capacity" });
            }

            vehicle.Capacity = newCapacity;
        }

        Stop? resolvedStop = vehicle.AssignedStop;
        var targetHasStopChange = false;
        Guid? targetStopId = vehicle.AssignedStopId;

        if (request.IsBackup == true)
        {
            if (request.HasAssignedStopId && request.AssignedStopId.HasValue)
            {
                throw new AppException(
                    ErrorCodes.ValidationError,
                    "Xe dự phòng không được gắn trạm cố định.",
                    new { field = "assignedStopId" });
            }

            targetHasStopChange = vehicle.AssignedStopId is not null;
            targetStopId = null;
        }
        else if (request.HasAssignedStopId)
        {
            targetHasStopChange = request.AssignedStopId != vehicle.AssignedStopId;
            targetStopId = request.AssignedStopId;
        }
        else if (request.IsBackup == false && vehicle.AssignedStopId is null)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Xe tuyến cố định phải chọn trạm phụ trách.",
                new { field = "assignedStopId" });
        }

        if (targetHasStopChange)
        {
            if (stats.ActiveTripCount > 0)
            {
                throw new AppException(
                    ErrorCodes.ValidationError,
                    "Không thể đổi trạm phụ trách khi xe đang có chuyến chưa hoàn tất hoặc chưa hủy.",
                    new { field = "assignedStopId" });
            }

            if (targetStopId.HasValue)
            {
                resolvedStop = await ValidateStationStopAsync(targetStopId.Value, ct);
                vehicle.AssignedStopId = resolvedStop.Id;
                vehicle.AssignedStop = resolvedStop;
            }
            else
            {
                resolvedStop = null;
                vehicle.AssignedStopId = null;
                vehicle.AssignedStop = null;
            }
        }

        if (request.IsActive.HasValue)
        {
            vehicle.IsActive = request.IsActive.Value;
        }

        if (request.HasFuelConsumptionLitersPer100Km)
        {
            vehicle.FuelConsumptionLitersPer100Km = ValidateOptionalRange(
                request.FuelConsumptionLitersPer100Km, MaxFuelConsumptionLitersPer100Km, "fuelConsumptionLitersPer100Km", "Mức tiêu hao nhiên liệu", "lít/100 km");
        }

        if (request.HasAverageSpeedKmh)
        {
            vehicle.AverageSpeedKmh = ValidateOptionalRange(
                request.AverageSpeedKmh, MaxAverageSpeedKmh, "averageSpeedKmh", "Vận tốc trung bình", "km/h");
        }

        vehicle.UpdatedAt = _timeProvider.GetUtcNow().ToUniversalTime();
        await SaveWithUniquePlateGuardAsync(ct);

        return ToResponse(vehicle, resolvedStop, stats.ActiveTripCount);
    }

    private async Task<Stop> ValidateStationStopAsync(Guid stopId, CancellationToken ct)
    {
        if (stopId == Guid.Empty)
        {
            throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy trạm phụ trách.");
        }

        var stop = await _repository.FindStopByIdAsync(stopId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy trạm phụ trách.");

        if (stop.IsCampus)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Xe tuyến cố định chỉ được gắn với trạm ngoài trường.",
                new { field = "assignedStopId" });
        }

        return stop;
    }

    private async Task SaveWithUniquePlateGuardAsync(CancellationToken ct)
    {
        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ux_vehicles_license_plate"
        })
        {
            throw new AppException(ErrorCodes.ValidationError, "Biển số xe đã tồn tại.", new { field = "licensePlate" });
        }
    }

    private static string ValidateRequiredText(string? raw, int maxLength, string field, string message)
    {
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength)
        {
            throw new AppException(ErrorCodes.ValidationError, message, new { field });
        }

        return trimmed;
    }

    private static string NormalizeLicensePlate(string? raw)
    {
        var normalized = raw?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized) || normalized.Length > MaxLicensePlateLength)
        {
            throw new AppException(ErrorCodes.ValidationError, "Biển số xe không hợp lệ.", new { field = "licensePlate" });
        }

        return normalized;
    }

    private static int ValidateCapacity(int? rawCapacity)
    {
        if (rawCapacity is null || rawCapacity.Value < 1)
        {
            throw new AppException(ErrorCodes.ValidationError, "Sức chứa của xe phải lớn hơn hoặc bằng 1.", new { field = "capacity" });
        }

        return rawCapacity.Value;
    }

    // Cột NUMERIC(5,2): làm tròn 2 chữ số để giá trị lưu và giá trị trả về luôn khớp nhau.
    private static decimal? ValidateOptionalRange(decimal? raw, decimal max, string field, string label, string unit)
    {
        if (raw is null)
        {
            return null;
        }

        var value = Math.Round(raw.Value, 2, MidpointRounding.AwayFromZero);
        if (value <= 0 || value > max)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                $"{label} phải lớn hơn 0 và không vượt quá {max:0} {unit}.",
                new { field });
        }

        return value;
    }

    private static VehicleResponse ToResponse(Vehicle vehicle, Stop? assignedStop, int activeTripCount) =>
        new(
            vehicle.Id,
            vehicle.Name,
            vehicle.LicensePlate,
            vehicle.Color,
            vehicle.Capacity,
            assignedStop is not null ? new VehicleStopDto(assignedStop.Id, assignedStop.Code, assignedStop.Name) : null,
            assignedStop is null,
            vehicle.IsActive,
            vehicle.FuelConsumptionLitersPer100Km,
            vehicle.AverageSpeedKmh,
            activeTripCount,
            vehicle.CreatedAt,
            vehicle.UpdatedAt);
}

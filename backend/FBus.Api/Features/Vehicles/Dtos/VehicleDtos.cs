using System.Text.Json.Serialization;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Vehicles.Dtos;

public sealed record VehicleStopDto(
    Guid Id,
    string Code,
    string Name);

public sealed record VehicleResponse(
    Guid Id,
    string Name,
    string LicensePlate,
    string Color,
    int Capacity,
    VehicleStopDto? AssignedStop,
    bool IsBackup,
    bool IsActive,
    decimal? FuelConsumptionLitersPer100Km,
    decimal? AverageSpeedKmh,
    int ActiveTripCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed class VehicleQuery
{
    public Guid? StopId { get; init; }
    public bool IncludeBackup { get; init; }
    public bool OnlyActive { get; init; }
    public DateOnly? ServiceDate { get; init; }
    public string? SlotKey { get; init; }
    public TripDirection? Direction { get; init; }
}

public sealed class CreateVehicleRequest
{
    public string? Name { get; init; }
    public string? LicensePlate { get; init; }
    public string? Color { get; init; }
    public int? Capacity { get; init; }
    public Guid? AssignedStopId { get; init; }
    public decimal? FuelConsumptionLitersPer100Km { get; init; }
    public decimal? AverageSpeedKmh { get; init; }
}

public sealed class UpdateVehicleRequest
{
    private Guid? _assignedStopId;
    private decimal? _fuelConsumptionLitersPer100Km;
    private decimal? _averageSpeedKmh;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LicensePlate { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Capacity { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? AssignedStopId
    {
        get => _assignedStopId;
        init
        {
            _assignedStopId = value;
            HasAssignedStopId = true;
        }
    }

    [JsonIgnore]
    public bool HasAssignedStopId { get; private set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsBackup { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsActive { get; init; }

    // Không gửi = giữ nguyên; gửi null tường minh = xóa về chưa khai báo (cùng cách với assignedStopId).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? FuelConsumptionLitersPer100Km
    {
        get => _fuelConsumptionLitersPer100Km;
        init
        {
            _fuelConsumptionLitersPer100Km = value;
            HasFuelConsumptionLitersPer100Km = true;
        }
    }

    [JsonIgnore]
    public bool HasFuelConsumptionLitersPer100Km { get; private set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? AverageSpeedKmh
    {
        get => _averageSpeedKmh;
        init
        {
            _averageSpeedKmh = value;
            HasAverageSpeedKmh = true;
        }
    }

    [JsonIgnore]
    public bool HasAverageSpeedKmh { get; private set; }
}

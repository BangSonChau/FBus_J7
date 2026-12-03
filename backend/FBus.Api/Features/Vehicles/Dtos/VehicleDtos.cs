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
}

public sealed class UpdateVehicleRequest
{
    private Guid? _assignedStopId;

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
}

namespace FBus.Api.Common;

public sealed record TripVehicleDto(
    Guid Id,
    string Name,
    string LicensePlate,
    string Color,
    int Capacity,
    bool IsActive);

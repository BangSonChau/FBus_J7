namespace FBus.Api.Features.Trips.Dtos;

public sealed class ChangeTripVehicleRequest
{
    public Guid? VehicleId { get; init; }
    public string? Reason { get; init; }
}

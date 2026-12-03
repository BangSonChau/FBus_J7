namespace FBus.Api.Features.Vehicles.Dtos;

public enum VehicleSuggestionKind
{
    WAITLIST_RESCUE,
    FUEL_SAVING,
}

public sealed record SuggestedVehicleDto(Guid Id, string Name, string LicensePlate, int Capacity);

public sealed record VehicleSuggestionResponse(
    Guid TripId,
    string TripCode,
    VehicleSuggestionKind Kind,
    SuggestedVehicleDto? CurrentVehicle,
    SuggestedVehicleDto SuggestedVehicle,
    string Reason,
    long? EstimatedSavingVnd);

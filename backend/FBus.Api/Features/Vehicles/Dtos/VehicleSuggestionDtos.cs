namespace FBus.Api.Features.Vehicles.Dtos;

public enum VehicleSuggestionKind
{
    WAITLIST_RESCUE,
    FUEL_SAVING,
    NO_SOLUTION,
}

public sealed record SuggestedVehicleDto(Guid Id, string Name, string LicensePlate, int Capacity);

public sealed record SuggestionSnapshotDto(
    SuggestedVehicleDto? Vehicle,
    int ConfirmedCount,
    int WaitlistedCount,
    int ServedCount,
    int UnservedCount,
    long? FuelCostVnd,
    DateTimeOffset EstimatedArrivalTime);

public sealed record SuggestionDeltaDto(
    int ServedCount,
    long? FuelCostVnd,
    int EtaMinutes);

public sealed record SuggestionComparisonDto(
    SuggestionSnapshotDto Before,
    SuggestionSnapshotDto? After,
    SuggestionDeltaDto? Delta,
    string? EtaWarning = null);

public sealed record VehicleSuggestionResponse(
    Guid TripId,
    string TripCode,
    VehicleSuggestionKind Kind,
    SuggestedVehicleDto? CurrentVehicle,
    SuggestedVehicleDto? SuggestedVehicle,
    string Reason,
    long? EstimatedSavingVnd,
    SuggestionComparisonDto Comparison);

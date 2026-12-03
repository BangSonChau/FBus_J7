namespace FBus.Api.Features.Stops.Dtos;

public sealed record StopResponse(
    Guid Id,
    string Code,
    string Name,
    string? Address,
    bool IsCampus,
    bool IsActive,
    int? ActiveTripCount = null);

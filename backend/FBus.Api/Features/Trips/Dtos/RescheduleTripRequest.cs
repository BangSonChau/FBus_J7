namespace FBus.Api.Features.Trips.Dtos;

public sealed class RescheduleTripRequest
{
    public DateTimeOffset? DepartureTime { get; init; }
    public string? Reason { get; init; }
}

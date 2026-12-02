namespace FBus.Api.Features.Violations.Dtos;

public sealed record StudentViolationsResponse(
    Guid StudentId,
    string FullName,
    string? StudentCode,
    DateTimeOffset? BookingBannedUntil,
    IReadOnlyList<NoShowViolationItemDto> Violations);

public sealed record NoShowViolationItemDto(
    Guid Id,
    Guid BookingId,
    Guid TripId,
    string TripCode,
    DateTimeOffset OccurredAt);

public sealed class UnbanStudentRequest
{
    public string? Reason { get; init; }
}

public sealed record UnbanStudentResponse(
    Guid StudentId,
    DateTimeOffset? BookingBannedUntil);

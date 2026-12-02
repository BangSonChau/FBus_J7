namespace FBus.Api.Features.Students.Dtos;

public sealed record StudentSearchItemDto(
    Guid Id,
    string FullName,
    string Email,
    string? StudentCode,
    DateTimeOffset? BookingBannedUntil);

using FBus.Api.Common;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Bookings.Dtos;

public enum BookingStatusGroup
{
    ACTIVE,
    HISTORY
}

public sealed record MyBookingResponse(
    Guid BookingId,
    BookingStatus Status,
    int? WaitlistPosition,
    bool CanCancel,
    DateTimeOffset? BoardedAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset CreatedAt,
    MyBookingTripDto Trip);

public sealed record MyBookingTripDto(
    Guid Id,
    string TripCode,
    DateOnly ServiceDate,
    string SlotKey,
    TripDirection Direction,
    MyBookingStopDto OriginStop,
    MyBookingStopDto DestinationStop,
    DateTimeOffset DepartureTime,
    string? VehicleLabel,
    TripVehicleDto? Vehicle,
    TripStatus Status);

public sealed record MyBookingStopDto(
    Guid Id,
    string Code,
    string Name);

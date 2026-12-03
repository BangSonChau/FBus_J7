using FBus.Api.Common;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Trips.Dtos;

public sealed record TripSummaryResponse(
    Guid Id,
    string TripCode,
    DateOnly ServiceDate,
    string SlotKey,
    TripDirection Direction,
    TripStopDto OriginStop,
    TripStopDto DestinationStop,
    DateTimeOffset DepartureTime,
    string? VehicleLabel,
    int Capacity,
    int AvailableSeats,
    int WaitlistCount,
    TripStatus Status,
    MyTripBookingDto? MyBooking,
    TripVehicleDto? Vehicle = null,
    DateTimeOffset? EstimatedArrivalTime = null);

public sealed record TripStopDto(
    Guid Id,
    string Code,
    string Name);

public sealed record MyTripBookingDto(
    Guid Id,
    BookingStatus Status,
    int? WaitlistPosition);

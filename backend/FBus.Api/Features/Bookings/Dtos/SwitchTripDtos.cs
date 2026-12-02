using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Bookings.Dtos;

public sealed record SwitchTripRequest(Guid TargetTripId);

public sealed record SwitchTripNewBookingDto(Guid BookingId, Guid TripId, BookingStatus Status);

public sealed record SwitchTripResponse(Guid CancelledBookingId, SwitchTripNewBookingDto NewBooking);

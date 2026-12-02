using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Bookings.Dtos;

public sealed record CreateBookingResponse(
    Guid BookingId,
    Guid TripId,
    BookingStatus Status,
    int? WaitlistPosition,
    DateTimeOffset CreatedAt);

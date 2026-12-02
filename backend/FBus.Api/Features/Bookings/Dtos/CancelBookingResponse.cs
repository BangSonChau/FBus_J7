using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Bookings.Dtos;

public sealed record CancelBookingResponse(
    Guid BookingId,
    BookingStatus Status,
    DateTimeOffset CancelledAt);

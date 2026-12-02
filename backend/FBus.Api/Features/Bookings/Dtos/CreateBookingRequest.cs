namespace FBus.Api.Features.Bookings.Dtos;

public sealed record CreateBookingRequest(bool JoinWaitlistIfFull = false);

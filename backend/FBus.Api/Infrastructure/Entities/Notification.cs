namespace FBus.Api.Infrastructure.Entities;

public enum NotificationType
{
    PICKUP_REMINDER,
    TRIP_RESCHEDULED,
    TRIP_CANCELLED,
    TRIP_VEHICLE_CHANGED,
    STOP_INFO_UPDATED,
    WAITLIST_PROMOTED,
    WAITLIST_EXPIRED,
    NO_SHOW_WARNING,
    BOOKING_RESTRICTED
}

public class Notification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public Guid? RelatedTripId { get; set; }
    public Guid? RelatedBookingId { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public User User { get; set; } = null!;
    public Trip? RelatedTrip { get; set; }
    public Booking? RelatedBooking { get; set; }
}

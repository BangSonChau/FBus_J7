namespace FBus.Api.Infrastructure.Entities;

public enum BookingStatus
{
    CONFIRMED,
    WAITLISTED,
    BOARDED,
    NO_SHOW,
    CANCELLED,
    EXPIRED
}

public class Booking
{
    public Guid Id { get; set; }
    public Guid TripId { get; set; }
    public Guid StudentId { get; set; }
    public DateOnly ServiceDate { get; set; }
    public required string SlotKey { get; set; }
    public TripDirection Direction { get; set; }
    public BookingStatus Status { get; set; }
    public int? QueueSeq { get; set; }
    public DateTimeOffset? BoardedAt { get; set; }
    public Guid? CheckedBy { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Trip Trip { get; set; } = null!;
    public User Student { get; set; } = null!;
    public User? Checker { get; set; }
}

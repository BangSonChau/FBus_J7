namespace FBus.Api.Infrastructure.Entities;

/// <summary>BR-21: mỗi vé bị chốt NO_SHOW sinh đúng 1 bản ghi vi phạm.</summary>
public class NoShowViolation
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid BookingId { get; set; }
    public Guid TripId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public User Student { get; set; } = null!;
    public Booking Booking { get; set; } = null!;
    public Trip Trip { get; set; } = null!;
}

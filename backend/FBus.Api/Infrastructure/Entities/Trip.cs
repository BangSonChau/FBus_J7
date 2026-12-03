namespace FBus.Api.Infrastructure.Entities;

public enum TripDirection
{
    TO_CAMPUS,
    FROM_CAMPUS
}

public enum TripStatus
{
    OPEN,
    LOCKED,
    BOARDING,
    COMPLETED,
    CANCELLED,
    DRAFT
}

public class Trip
{
    public Guid Id { get; set; }
    public required string TripCode { get; set; }
    public DateOnly ServiceDate { get; set; }
    public required string SlotKey { get; set; }
    public TripDirection Direction { get; set; }
    public Guid OriginStopId { get; set; }
    public Guid DestinationStopId { get; set; }
    public DateTimeOffset DepartureTime { get; set; }
    public int Capacity { get; set; }
    public int AvailableSeats { get; set; }
    public int NextQueueSeq { get; set; } = 1;
    public Guid? VehicleId { get; set; }
    public string? VehicleLabel { get; set; }
    public TripStatus Status { get; set; } = TripStatus.OPEN;
    public DateTimeOffset? ReminderSentAt { get; set; }
    public Guid CreatedBy { get; set; }
    public int Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Stop OriginStop { get; set; } = null!;
    public Stop DestinationStop { get; set; } = null!;
    public Vehicle? Vehicle { get; set; }
    public User Creator { get; set; } = null!;
    public ICollection<Booking> Bookings { get; set; } = [];
}

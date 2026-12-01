namespace FBus.Api.Infrastructure.Entities;

public enum UserRole
{
    STUDENT,
    COORDINATOR,
    ADMIN
}

public class User
{
    public Guid Id { get; set; }
    public string? GoogleSubject { get; set; }
    public string? StudentCode { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string? Phone { get; set; }
    public UserRole Role { get; set; }
    public DateTimeOffset? BookingBannedUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Booking> Bookings { get; set; } = [];
    public ICollection<Trip> CreatedTrips { get; set; } = [];
}

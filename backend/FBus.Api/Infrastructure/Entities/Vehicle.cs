namespace FBus.Api.Infrastructure.Entities;

public class Vehicle
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string LicensePlate { get; set; }
    public required string Color { get; set; }
    public int Capacity { get; set; }
    public Guid? AssignedStopId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Stop? AssignedStop { get; set; }
    public ICollection<Trip> Trips { get; set; } = [];
}

namespace FBus.Api.Infrastructure.Entities;

public class StopRoute
{
    public Guid StopId { get; set; }
    public int DistanceMeters { get; set; }
    public int DurationSeconds { get; set; }
    public required string Geometry { get; set; }
    public required string Source { get; set; }
    public DateTimeOffset ComputedAt { get; set; }

    public Stop Stop { get; set; } = null!;
}

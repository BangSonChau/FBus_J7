namespace FBus.Api.Infrastructure.Entities;

public class Stop
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? Address { get; set; }
    public bool IsCampus { get; set; }
    public bool IsActive { get; set; } = true;
}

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
    /// <summary>Mức tiêu hao nhiên liệu (lít/100 km); null = chưa khai báo, xe không tham gia gợi ý đổi xe (BR-29).</summary>
    public decimal? FuelConsumptionLitersPer100Km { get; set; }
    /// <summary>Vận tốc trung bình (km/h); null = chưa khai báo, giờ đến dự kiến dùng thời gian tuyến (BR-28, BR-29).</summary>
    public decimal? AverageSpeedKmh { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Stop? AssignedStop { get; set; }
    public ICollection<Trip> Trips { get; set; } = [];
}

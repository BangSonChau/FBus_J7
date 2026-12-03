using System.ComponentModel.DataAnnotations;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Trips.Dtos;

public sealed record CreateTripRequest
{
    [Required(ErrorMessage = "Thiếu ngày chạy (serviceDate).")]
    public DateOnly? ServiceDate { get; init; }

    [Required(ErrorMessage = "Thiếu khung slot (slotKey).")]
    [MaxLength(30)]
    public string? SlotKey { get; init; }

    [Required(ErrorMessage = "Thiếu chiều di chuyển (direction).")]
    public TripDirection? Direction { get; init; }

    [Required(ErrorMessage = "Thiếu điểm xuất phát (originStopId).")]
    public Guid? OriginStopId { get; init; }

    [Required(ErrorMessage = "Thiếu điểm kết thúc (destinationStopId).")]
    public Guid? DestinationStopId { get; init; }

    [Required(ErrorMessage = "Thiếu giờ khởi hành (departureTime).")]
    public DateTimeOffset? DepartureTime { get; init; }

    [Required(ErrorMessage = "Thiếu xe (vehicleId).")]
    public Guid? VehicleId { get; init; }

    public int? Capacity { get; init; }

    [MaxLength(80)]
    public string? VehicleLabel { get; init; }

    public bool PublishNow { get; init; } = false;
}

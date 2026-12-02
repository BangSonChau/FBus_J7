using System.ComponentModel.DataAnnotations;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Trips.Dtos;

public sealed record TripSearchQuery
{
    [Required(ErrorMessage = "Thiếu tham số date (YYYY-MM-DD).")]
    public string? Date { get; init; }

    public TripDirection? Direction { get; init; }

    public Guid? OriginStopId { get; init; }

    public Guid? DestinationStopId { get; init; }

    public string? SlotKey { get; init; }
}

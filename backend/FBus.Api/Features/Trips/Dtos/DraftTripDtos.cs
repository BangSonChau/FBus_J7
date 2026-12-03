using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Trips.Dtos;

public sealed record PublishDayRequest
{
    [Required(ErrorMessage = "Thiếu ngày chạy (serviceDate).")]
    public DateOnly? ServiceDate { get; init; }
}

public sealed record PublishFailureDto(string TripCode, string Reason);

public sealed record PublishDayResponse(
    DateOnly ServiceDate,
    int PublishedCount,
    IReadOnlyList<TripSummaryResponse> Trips);

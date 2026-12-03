namespace FBus.Api.Features.Trips.Dtos;

/// <summary>
/// PATCH /admin/trips/{id}: cần ít nhất 1 trường. <c>Reason</c> chỉ bắt buộc khi <c>DepartureTime</c> thực sự đổi (BR-18).
/// </summary>
public sealed class RescheduleTripRequest
{
    public DateTimeOffset? DepartureTime { get; init; }
    public int? Capacity { get; init; }
    public string? Reason { get; init; }
}

using System.Globalization;
using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Features.Trips.Repositories;

namespace FBus.Api.Features.Trips.Services;

public sealed class TripService(TripRepository repository)
{
    private readonly TripRepository _repository = repository;

    public Task<IReadOnlyList<TripSummaryResponse>> SearchTripsAsync(
        TripSearchQuery query,
        Guid currentUserId,
        CancellationToken ct = default)
    {
        var rawDate = query.Date?.Trim();
        if (!DateOnly.TryParseExact(rawDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var serviceDate))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Ngày chạy phải đúng định dạng YYYY-MM-DD.",
                new { field = "date" });
        }

        var slotKey = string.IsNullOrWhiteSpace(query.SlotKey) ? null : query.SlotKey.Trim();

        return _repository.SearchAsync(
            serviceDate,
            query.Direction,
            query.OriginStopId,
            query.DestinationStopId,
            slotKey,
            currentUserId,
            ct);
    }
}

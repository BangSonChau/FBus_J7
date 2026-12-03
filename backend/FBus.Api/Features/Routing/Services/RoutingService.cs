using System.Text.Json;
using FBus.Api.Common;
using FBus.Api.Features.Routing.Dtos;
using FBus.Api.Features.Routing.Repositories;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Routing.Services;

public sealed class RoutingService(
    RoutingRepository repository,
    IRouteProvider routeProvider,
    TimeProvider timeProvider)
{
    private const string RouteSource = "OPENROUTESERVICE";

    private readonly RoutingRepository _repository = repository;
    private readonly IRouteProvider _routeProvider = routeProvider;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<StopRouteResponse> RefreshStopRouteAsync(Guid stopId, CancellationToken ct = default)
    {
        var stop = await _repository.FindStopByIdAsync(stopId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy điểm tập kết.");

        if (stop.IsCampus || !stop.Latitude.HasValue || !stop.Longitude.HasValue)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Chỉ tính tuyến cho trạm ngoài trường đã có đủ tọa độ.");
        }

        var campus = await _repository.FindActiveCampusWithCoordinatesAsync(ct)
            ?? throw new AppException(
                ErrorCodes.ValidationError,
                "Chưa có trạm trường đang hoạt động có đủ tọa độ.");

        RouteResult result;
        try
        {
            result = await _routeProvider.GetRouteAsync(
                new GeoPoint(stop.Latitude.Value, stop.Longitude.Value),
                new GeoPoint(campus.Latitude!.Value, campus.Longitude!.Value),
                ct);
        }
        catch (RouteProviderUnavailableException)
        {
            throw new AppException(
                ErrorCodes.ServiceUnavailable,
                "Dịch vụ tính đường tạm thời không khả dụng, vui lòng thử lại sau.");
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var entity = new StopRoute
        {
            StopId = stop.Id,
            DistanceMeters = result.DistanceMeters,
            DurationSeconds = result.DurationSeconds,
            Geometry = JsonSerializer.Serialize(result.Coordinates),
            Source = RouteSource,
            ComputedAt = nowUtc,
        };

        await _repository.UpsertRouteAsync(entity, ct);

        return new StopRouteResponse(
            entity.StopId,
            entity.DistanceMeters,
            entity.DurationSeconds,
            result.Coordinates,
            entity.ComputedAt);
    }

    public async Task<IReadOnlyList<StopRouteResponse>> GetAllAsync(CancellationToken ct = default)
    {
        var routes = await _repository.GetAllRoutesAsync(ct);

        return routes
            .Select(r => new StopRouteResponse(
                r.StopId,
                r.DistanceMeters,
                r.DurationSeconds,
                JsonSerializer.Deserialize<List<double[]>>(r.Geometry) ?? [],
                r.ComputedAt))
            .ToList();
    }
}

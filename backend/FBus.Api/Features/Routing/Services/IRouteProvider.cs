using FBus.Api.Features.Routing.Dtos;

namespace FBus.Api.Features.Routing.Services;

public interface IRouteProvider
{
    Task<RouteResult> GetRouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default);
}

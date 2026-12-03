namespace FBus.Api.Features.Routing.Dtos;

public sealed record GeoPoint(double Lat, double Lng);

public sealed record RouteResult(
    int DistanceMeters,
    int DurationSeconds,
    IReadOnlyList<double[]> Coordinates);

public sealed record StopRouteResponse(
    Guid StopId,
    int DistanceMeters,
    int DurationSeconds,
    IReadOnlyList<double[]> Geometry,
    DateTimeOffset ComputedAt);

public sealed class RouteProviderUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Features.Routing.Dtos;
using FBus.Api.Features.Routing.Options;
using Microsoft.Extensions.Options;

namespace FBus.Api.Features.Routing.Services;

public sealed class OpenRouteServiceClient(
    HttpClient httpClient,
    IOptions<OpenRouteServiceOptions> options) : IRouteProvider
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly OpenRouteServiceOptions _options = options.Value;

    public async Task<RouteResult> GetRouteAsync(GeoPoint from, GeoPoint to, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new RouteProviderUnavailableException("Thiếu cấu hình OpenRouteService:ApiKey.");
        }

        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://api.heigit.org/openrouteservice"
            : _options.BaseUrl.TrimEnd('/');

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{baseUrl}/v2/directions/driving-car/geojson");
        request.Headers.TryAddWithoutValidation("Authorization", _options.ApiKey.Trim());
        request.Content = JsonContent.Create(new
        {
            coordinates = new[]
            {
                new[] { from.Lng, from.Lat },
                new[] { to.Lng, to.Lat },
            },
        });

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new RouteProviderUnavailableException("Không thể kết nối OpenRouteService.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new RouteProviderUnavailableException(
                    $"OpenRouteService trả về mã {(int)response.StatusCode}.");
            }

            OrsGeoJsonResponse? payload;
            try
            {
                payload = await response.Content.ReadFromJsonAsync<OrsGeoJsonResponse>(cancellationToken: ct);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or TaskCanceledException)
            {
                throw new RouteProviderUnavailableException("Phản hồi OpenRouteService không hợp lệ.", ex);
            }

            var feature = payload?.Features?.FirstOrDefault();
            var summary = feature?.Properties?.Summary;
            var coordinates = feature?.Geometry?.Coordinates;

            if (summary is null || coordinates is null || coordinates.Count < 2)
            {
                throw new RouteProviderUnavailableException("OpenRouteService không trả về tuyến đường hợp lệ.");
            }

            return new RouteResult(
                (int)Math.Round(summary.Distance),
                (int)Math.Round(summary.Duration),
                coordinates);
        }
    }

    private sealed class OrsGeoJsonResponse
    {
        [JsonPropertyName("features")]
        public List<OrsFeature>? Features { get; init; }
    }

    private sealed class OrsFeature
    {
        [JsonPropertyName("properties")]
        public OrsProperties? Properties { get; init; }

        [JsonPropertyName("geometry")]
        public OrsGeometry? Geometry { get; init; }
    }

    private sealed class OrsProperties
    {
        [JsonPropertyName("summary")]
        public OrsSummary? Summary { get; init; }
    }

    private sealed class OrsSummary
    {
        [JsonPropertyName("distance")]
        public double Distance { get; init; }

        [JsonPropertyName("duration")]
        public double Duration { get; init; }
    }

    private sealed class OrsGeometry
    {
        [JsonPropertyName("coordinates")]
        public List<double[]>? Coordinates { get; init; }
    }
}

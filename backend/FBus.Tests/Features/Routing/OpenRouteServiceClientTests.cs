using System.Net;
using System.Text;
using System.Text.Json;
using FBus.Api.Features.Routing.Dtos;
using FBus.Api.Features.Routing.Options;
using FBus.Api.Features.Routing.Services;
using Microsoft.Extensions.Options;

namespace FBus.Tests.Features.Routing;

public sealed class OpenRouteServiceClientTests
{
    [Fact]
    public async Task ParsesSummaryAndGeometry()
    {
        string? capturedUrl = null;
        string? capturedAuth = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            capturedUrl = req.RequestUri?.ToString();
            capturedAuth = req.Headers.TryGetValues("Authorization", out var vals) ? vals.FirstOrDefault() : null;
            capturedBody = req.Content is not null ? await req.Content.ReadAsStringAsync(ct) : null;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                {
                  "features": [
                    {
                      "properties": {
                        "summary": {
                          "distance": 4520.6,
                          "duration": 719.4
                        }
                      },
                      "geometry": {
                        "coordinates": [
                          [106.801, 10.875],
                          [106.805, 10.858],
                          [106.809, 10.841]
                        ]
                      }
                    }
                  ]
                }
                """, Encoding.UTF8, "application/json"),
            };
        });

        using var httpClient = new HttpClient(handler);
        var client = new OpenRouteServiceClient(
            httpClient,
            Options.Create(new OpenRouteServiceOptions
            {
                ApiKey = "ey-test-token",
                BaseUrl = "https://api.heigit.org/openrouteservice/",
            }));

        var result = await client.GetRouteAsync(
            new GeoPoint(10.875, 106.801),
            new GeoPoint(10.841, 106.809));

        Assert.Equal("https://api.heigit.org/openrouteservice/v2/directions/driving-car/geojson", capturedUrl);
        Assert.Equal("ey-test-token", capturedAuth);

        using var doc = JsonDocument.Parse(capturedBody!);
        var coords = doc.RootElement.GetProperty("coordinates");
        Assert.Equal(106.801, coords[0][0].GetDouble(), 4);
        Assert.Equal(10.875, coords[0][1].GetDouble(), 4);

        Assert.Equal(4521, result.DistanceMeters);
        Assert.Equal(719, result.DurationSeconds);
        Assert.Equal(3, result.Coordinates.Count);
        Assert.Equal([106.801, 10.875], result.Coordinates[0]);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Http429Or500_ThrowsProviderUnavailable(HttpStatusCode statusCode)
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(statusCode)));

        using var httpClient = new HttpClient(handler);
        var client = new OpenRouteServiceClient(
            httpClient,
            Options.Create(new OpenRouteServiceOptions { ApiKey = "ey-test-token" }));

        await Assert.ThrowsAsync<RouteProviderUnavailableException>(() =>
            client.GetRouteAsync(new GeoPoint(10.875, 106.801), new GeoPoint(10.841, 106.809)));
    }

    [Fact]
    public async Task TimeoutOrMissingApiKey_ThrowsProviderUnavailable()
    {
        var missingKeyClient = new OpenRouteServiceClient(
            new HttpClient(new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)))),
            Options.Create(new OpenRouteServiceOptions { ApiKey = "  " }));

        await Assert.ThrowsAsync<RouteProviderUnavailableException>(() =>
            missingKeyClient.GetRouteAsync(new GeoPoint(10.875, 106.801), new GeoPoint(10.841, 106.809)));

        var timeoutHandler = new StubHttpMessageHandler((_, _) =>
            throw new TaskCanceledException("Simulated timeout"));
        var timeoutClient = new OpenRouteServiceClient(
            new HttpClient(timeoutHandler),
            Options.Create(new OpenRouteServiceOptions { ApiKey = "ey-test-token" }));

        await Assert.ThrowsAsync<RouteProviderUnavailableException>(() =>
            timeoutClient.GetRouteAsync(new GeoPoint(10.875, 106.801), new GeoPoint(10.841, 106.809)));
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }
}

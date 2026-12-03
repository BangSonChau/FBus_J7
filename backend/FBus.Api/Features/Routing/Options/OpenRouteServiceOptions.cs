namespace FBus.Api.Features.Routing.Options;

public sealed class OpenRouteServiceOptions
{
    public const string SectionName = "OpenRouteService";

    public string? ApiKey { get; set; }
    public string BaseUrl { get; set; } = "https://api.heigit.org/openrouteservice";
}

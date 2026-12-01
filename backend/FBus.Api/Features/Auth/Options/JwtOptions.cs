namespace FBus.Api.Features.Auth.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "FBus.Api";
    public string Audience { get; set; } = "FBus.Web";
    public int ExpirationMinutes { get; set; } = 480;
}

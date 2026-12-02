using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FBus.Tests.Features.Stops;

public sealed class StopsWebApplicationFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("BackgroundJobs:Enabled", "false");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Google:ClientId"] = "test-google-client-id.apps.googleusercontent.com",
            ["Jwt:SigningKey"] = "fbus-stops-integration-test-jwt-signing-key-32+!",
            ["Jwt:Issuer"] = "FBus.Api",
            ["Jwt:Audience"] = "FBus.Web",
            ["Jwt:ExpirationMinutes"] = "60",
            ["Seed:AdminEmails"] = "",
            ["Seed:CoordinatorEmails"] = "",
        };

        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        // Nạp lại SAU backend/FBus.Api/.env của máy dev ⇒ test không đụng DB dev thật.
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
    }
}

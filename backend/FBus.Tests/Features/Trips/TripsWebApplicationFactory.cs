using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Trips;

public sealed class TripsWebApplicationFactory(string connectionString) : WebApplicationFactory<Program>
{
    public FakeTimeProvider TimeProvider { get; } = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("BackgroundJobs:Enabled", "false");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Google:ClientId"] = "test-google-client-id.apps.googleusercontent.com",
            ["Jwt:SigningKey"] = "fbus-trips-integration-test-jwt-signing-key-32+!",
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

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);
        });
    }
}

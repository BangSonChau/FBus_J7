using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FBus.Tests.Features.Bookings;

public sealed class BookingsWebApplicationFactory(string connectionString, TimeProvider? timeProvider = null)
    : WebApplicationFactory<Program>
{
    private readonly string _connectionString = connectionString;
    private readonly TimeProvider? _timeProvider = timeProvider;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("BackgroundJobs:Enabled", "false");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = _connectionString,
            ["Google:ClientId"] = "test-google-client-id.apps.googleusercontent.com",
            ["Jwt:SigningKey"] = "fbus-bookings-integration-test-jwt-signing-key-32+!",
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

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));

        if (_timeProvider is not null)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(_timeProvider);
            });
        }
    }
}

using FBus.Api.Common;
using FBus.Api.Features.Auth.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace FBus.Tests.Features.Auth;

public sealed class AuthWebApplicationFactory(
    string connectionString,
    string environmentName = "Development") : WebApplicationFactory<Program>
{
    public const string TestSigningKey = "fbus-integration-test-jwt-signing-key-at-least-32-chars!";

    public FakeGoogleTokenValidator GoogleValidator { get; } = new();
    public FakeTimeProvider TimeProvider { get; } = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environmentName);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString,
                ["Google:ClientId"] = "test-google-client-id.apps.googleusercontent.com",
                ["Jwt:SigningKey"] = TestSigningKey,
                ["Jwt:Issuer"] = "FBus.Api",
                ["Jwt:Audience"] = "FBus.Web",
                ["Jwt:ExpirationMinutes"] = "60",
                ["Seed:AdminEmails"] = "",
                ["Seed:CoordinatorEmails"] = "",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);

            services.RemoveAll<IGoogleTokenValidator>();
            services.AddSingleton<IGoogleTokenValidator>(GoogleValidator);

            // Chỉ gắn route kiểm thử RBAC trong test host, không thêm route ngoài spec vào FBus.Api.
            services.AddSingleton<IStartupFilter, TestRbacEndpointsStartupFilter>();
        });
    }

    private sealed class TestRbacEndpointsStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);

            if (app is IEndpointRouteBuilder endpoints)
            {
                endpoints.MapGet("/_test/protected", (HttpContext ctx) =>
                    Results.Ok(ApiResponse.Ok(new
                    {
                        userId = ctx.User.GetUserId(),
                        role = ctx.User.GetUserRole().ToString(),
                    })));

                endpoints.MapGet("/_test/admin-only", (HttpContext ctx) =>
                    Results.Ok(ApiResponse.Ok(new
                    {
                        userId = ctx.User.GetUserId(),
                        role = ctx.User.GetUserRole().ToString(),
                    })))
                    .RequireAuthorization(new AuthorizeAttribute { Roles = nameof(UserRole.ADMIN) });
            }
        };
    }
}

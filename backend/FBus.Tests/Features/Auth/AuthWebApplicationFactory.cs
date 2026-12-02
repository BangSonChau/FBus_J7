using FBus.Api.Common;
using FBus.Api.Features.Auth.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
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
        builder.UseSetting("BackgroundJobs:Enabled", "false");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Google:ClientId"] = "test-google-client-id.apps.googleusercontent.com",
            ["Jwt:SigningKey"] = TestSigningKey,
            ["Jwt:Issuer"] = "FBus.Api",
            ["Jwt:Audience"] = "FBus.Web",
            ["Jwt:ExpirationMinutes"] = "60",
            ["Seed:AdminEmails"] = "",
            ["Seed:CoordinatorEmails"] = "",
        };

        // UseSetting: có sẵn cho phần Program.cs đọc ngay khi khởi tạo (Jwt:SigningKey).
        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);

        // Nạp lại SAU backend/FBus.Api/.env của máy dev ⇒ test không ghi vào DB dev thật.
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);

            services.RemoveAll<IGoogleTokenValidator>();
            services.AddSingleton<IGoogleTokenValidator>(GoogleValidator);

            // Chỉ đăng ký controller test RBAC trong test host, không thêm route ngoài spec vào FBus.Api.
            services.AddControllers().AddApplicationPart(typeof(TestRbacController).Assembly);
        });
    }
}

[ApiController]
[Route("_test")]
public sealed class TestRbacController : ControllerBase
{
    [HttpGet("protected")]
    public ActionResult<ApiResponse<object>> Protected() =>
        Ok(ApiResponse.Ok<object>(new
        {
            userId = User.GetUserId(),
            role = User.GetUserRole().ToString(),
        }));

    [HttpGet("admin-only")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    public ActionResult<ApiResponse<object>> AdminOnly() =>
        Ok(ApiResponse.Ok<object>(new
        {
            userId = User.GetUserId(),
            role = User.GetUserRole().ToString(),
        }));
}

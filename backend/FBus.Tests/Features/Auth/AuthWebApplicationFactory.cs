using FBus.Api.Common;
using FBus.Api.Features.Auth.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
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

        // UseSetting nạp trước khi Program.cs chạy WebApplication.CreateBuilder (cả DB lẫn Jwt:SigningKey).
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Google:ClientId", "test-google-client-id.apps.googleusercontent.com");
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Jwt:Issuer", "FBus.Api");
        builder.UseSetting("Jwt:Audience", "FBus.Web");
        builder.UseSetting("Jwt:ExpirationMinutes", "60");
        builder.UseSetting("Seed:AdminEmails", "");
        builder.UseSetting("Seed:CoordinatorEmails", "");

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

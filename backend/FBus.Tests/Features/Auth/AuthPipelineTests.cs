using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Auth.Options;
using FBus.Api.Features.Auth.Services;
using Microsoft.Extensions.Options;

namespace FBus.Tests.Features.Auth;

/// <summary>Các test pipeline Auth không cần PostgreSQL (chạy nhanh cả khi chưa bật Docker).</summary>
public sealed class AuthPipelineTests
{
    private const string DummyConnectionString = "Host=127.0.0.1;Port=1;Database=fbus;Username=fbus;Password=fbus;Timeout=1";

    [Fact]
    public async Task GoogleLogin_InvalidIdToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new AuthWebApplicationFactory(DummyConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/google",
            new GoogleLoginRequest("invalid-google-token"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.Unauthorized);
    }

    [Fact]
    public async Task GoogleLogin_MissingIdToken_Returns400ValidationErrorEnvelope()
    {
        await using var factory = new AuthWebApplicationFactory(DummyConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutTokenOrMalformedToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new AuthWebApplicationFactory(DummyConnectionString);
        using var client = factory.CreateClient();

        var noTokenRes = await client.GetAsync("/_test/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, noTokenRes.StatusCode);
        await AssertErrorEnvelopeAsync(noTokenRes, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-valid-jwt");
        var badTokenRes = await client.GetAsync("/_test/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, badTokenRes.StatusCode);
        await AssertErrorEnvelopeAsync(badTokenRes, ErrorCodes.Unauthorized);
    }

    [Fact]
    public async Task DevLogin_OutsideDevelopment_IsDisabledAndReturns404()
    {
        await using var factory = new AuthWebApplicationFactory(DummyConnectionString, environmentName: "Production");
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest("admin@fbus.local"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task HealthEndpoint_WithoutToken_RemainsAnonymousAndReturns200()
    {
        await using var factory = new AuthWebApplicationFactory(DummyConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GoogleTokenValidator_MissingClientId_ThrowsUnauthorizedWithoutNetwork()
    {
        var validator = new GoogleTokenValidator(Options.Create(new GoogleAuthOptions { ClientId = string.Empty }), Microsoft.Extensions.Logging.Abstractions.NullLogger<GoogleTokenValidator>.Instance);

        var ex = await Assert.ThrowsAsync<AppException>(() => validator.ValidateAsync("any-token"));

        Assert.Equal(ErrorCodes.Unauthorized, ex.Code);
    }

    private static async Task AssertErrorEnvelopeAsync(HttpResponseMessage response, string expectedCode)
    {
        var raw = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        var error = root.GetProperty("error");
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }
}

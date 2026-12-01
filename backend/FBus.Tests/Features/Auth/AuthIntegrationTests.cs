using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Auth.Options;
using FBus.Api.Features.Auth.Services;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FBus.Tests.Features.Auth;

[Collection(PostgresCollection.Name)]
public sealed class AuthIntegrationTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task GoogleLogin_NewEmail_AutoCreatesStudentAndIssuesJwtWithSubAndRole()
    {
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        var email = $"new.student.{Guid.NewGuid():N}@gmail.com";
        var subject = $"google-sub-{Guid.NewGuid():N}";
        factory.GoogleValidator.Register(
            "valid-new-student-token",
            new GoogleTokenPayload(subject, email, "Nguyễn Văn Sinh Viên", true));

        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/google",
            new GoogleLoginRequest("valid-new-student-token"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.True(envelope.Success);
        Assert.Equal(email, envelope.Data.User.Email);
        Assert.Equal("Nguyễn Văn Sinh Viên", envelope.Data.User.FullName);
        Assert.Equal(UserRole.STUDENT, envelope.Data.User.Role);
        Assert.Equal(factory.TimeProvider.GetUtcNow().AddMinutes(60), envelope.Data.ExpiresAt);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(envelope.Data.AccessToken);
        Assert.Equal(envelope.Data.User.Id.ToString(), jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal(nameof(UserRole.STUDENT), jwt.Claims.Single(c => c.Type == "role").Value);

        await using var db = _postgres.CreateDbContext();
        var saved = await db.Users.SingleAsync(u => u.Id == envelope.Data.User.Id);
        Assert.Equal(subject, saved.GoogleSubject);
        Assert.Equal(UserRole.STUDENT, saved.Role);
    }

    [Fact]
    public async Task GoogleLogin_SeededAdminAndCoordinator_KeepsSeededRoleAndLinksGoogleSubject()
    {
        var adminEmail = $"seeded.admin.{Guid.NewGuid():N}@gmail.com";
        var coordinatorEmail = $"seeded.coord.{Guid.NewGuid():N}@gmail.com";
        await using (var db = _postgres.CreateDbContext())
        {
            db.Users.AddRange(
                new User
                {
                    Id = Guid.NewGuid(),
                    Email = adminEmail,
                    FullName = "Admin 1",
                    Role = UserRole.ADMIN,
                    CreatedAt = DateTimeOffset.UtcNow,
                },
                new User
                {
                    Id = Guid.NewGuid(),
                    Email = coordinatorEmail,
                    FullName = "Coordinator 1",
                    Role = UserRole.COORDINATOR,
                    CreatedAt = DateTimeOffset.UtcNow,
                });
            await db.SaveChangesAsync();
        }

        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        var adminSub = $"google-admin-{Guid.NewGuid():N}";
        var coordSub = $"google-coord-{Guid.NewGuid():N}";
        factory.GoogleValidator.Register("admin-token", new GoogleTokenPayload(adminSub, adminEmail.ToUpperInvariant(), "Trưởng Nhóm", true));
        factory.GoogleValidator.Register("coord-token", new GoogleTokenPayload(coordSub, coordinatorEmail, "Điều Phối Viên", true));

        using var client = factory.CreateClient();

        var adminRes = await client.PostAsJsonAsync("/api/v1/auth/google", new GoogleLoginRequest("admin-token"));
        Assert.Equal(HttpStatusCode.OK, adminRes.StatusCode);
        var adminEnvelope = await adminRes.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(adminEnvelope);
        Assert.Equal(UserRole.ADMIN, adminEnvelope.Data.User.Role);
        Assert.Equal("Trưởng Nhóm", adminEnvelope.Data.User.FullName);

        var coordRes = await client.PostAsJsonAsync("/api/v1/auth/google", new GoogleLoginRequest("coord-token"));
        Assert.Equal(HttpStatusCode.OK, coordRes.StatusCode);
        var coordEnvelope = await coordRes.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(coordEnvelope);
        Assert.Equal(UserRole.COORDINATOR, coordEnvelope.Data.User.Role);

        await using (var db = _postgres.CreateDbContext())
        {
            var adminUser = await db.Users.SingleAsync(u => u.Email == adminEmail);
            Assert.Equal(adminSub, adminUser.GoogleSubject);
            Assert.Equal(UserRole.ADMIN, adminUser.Role);

            var coordUser = await db.Users.SingleAsync(u => u.Email == coordinatorEmail);
            Assert.Equal(coordSub, coordUser.GoogleSubject);
            Assert.Equal(UserRole.COORDINATOR, coordUser.Role);
        }
    }

    [Fact]
    public async Task GoogleLogin_InvalidIdToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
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
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/google", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutTokenOrMalformedToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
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
    public async Task ProtectedEndpoint_ExpiredJwt_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        var email = $"expiring.{Guid.NewGuid():N}@gmail.com";
        factory.GoogleValidator.Register(
            "expiring-token",
            new GoogleTokenPayload($"sub-{Guid.NewGuid():N}", email, "SV Hết Hạn", true));

        using var client = factory.CreateClient();
        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/google", new GoogleLoginRequest("expiring-token"));
        var loginBody = await loginRes.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(loginBody);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.Data.AccessToken);

        var okBeforeExpiry = await client.GetAsync("/_test/protected");
        Assert.Equal(HttpStatusCode.OK, okBeforeExpiry.StatusCode);

        // Giả lập thời gian vượt quá ExpirationMinutes (60p) bằng FakeTimeProvider — không dùng Thread.Sleep.
        factory.TimeProvider.Advance(TimeSpan.FromMinutes(61));

        var expiredRes = await client.GetAsync("/_test/protected");
        Assert.Equal(HttpStatusCode.Unauthorized, expiredRes.StatusCode);
        await AssertErrorEnvelopeAsync(expiredRes, ErrorCodes.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_CalledByStudentOrCoordinator_Returns403ForbiddenRoleEnvelope()
    {
        var adminEmail = $"rbac.admin.{Guid.NewGuid():N}@gmail.com";
        var coordEmail = $"rbac.coord.{Guid.NewGuid():N}@gmail.com";
        var studentEmail = $"rbac.student.{Guid.NewGuid():N}@gmail.com";

        await using (var db = _postgres.CreateDbContext())
        {
            db.Users.AddRange(
                new User { Id = Guid.NewGuid(), Email = adminEmail, FullName = "Admin RBAC", Role = UserRole.ADMIN, CreatedAt = DateTimeOffset.UtcNow },
                new User { Id = Guid.NewGuid(), Email = coordEmail, FullName = "Coord RBAC", Role = UserRole.COORDINATOR, CreatedAt = DateTimeOffset.UtcNow },
                new User { Id = Guid.NewGuid(), Email = studentEmail, FullName = "Student RBAC", Role = UserRole.STUDENT, CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        // STUDENT gọi route ADMIN ⇒ 403 FORBIDDEN_ROLE
        var studentToken = await DevLoginTokenAsync(client, studentEmail);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var studentRes = await client.GetAsync("/_test/admin-only");
        Assert.Equal(HttpStatusCode.Forbidden, studentRes.StatusCode);
        await AssertErrorEnvelopeAsync(studentRes, ErrorCodes.ForbiddenRole);

        // COORDINATOR gọi route ADMIN ⇒ 403 FORBIDDEN_ROLE
        var coordToken = await DevLoginTokenAsync(client, coordEmail);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coordToken);
        var coordRes = await client.GetAsync("/_test/admin-only");
        Assert.Equal(HttpStatusCode.Forbidden, coordRes.StatusCode);
        await AssertErrorEnvelopeAsync(coordRes, ErrorCodes.ForbiddenRole);

        // ADMIN gọi route ADMIN ⇒ 200 OK
        var adminToken = await DevLoginTokenAsync(client, adminEmail);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var adminRes = await client.GetAsync("/_test/admin-only");
        Assert.Equal(HttpStatusCode.OK, adminRes.StatusCode);
    }

    [Fact]
    public async Task DevLogin_InDevelopment_UnknownEmailReturns404()
    {
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/dev-login",
            new DevLoginRequest($"missing.{Guid.NewGuid():N}@gmail.com"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task DevLogin_OutsideDevelopment_IsDisabledAndReturns404()
    {
        var email = $"prod.user.{Guid.NewGuid():N}@gmail.com";
        await using (var db = _postgres.CreateDbContext())
        {
            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                FullName = "Prod User",
                Role = UserRole.ADMIN,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString, environmentName: "Production");
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(email));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task HealthEndpoint_WithoutToken_RemainsAnonymousAndReturns200()
    {
        await using var factory = new AuthWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GoogleTokenValidator_MissingClientId_ThrowsUnauthorizedWithoutNetwork()
    {
        var validator = new GoogleTokenValidator(Options.Create(new GoogleAuthOptions { ClientId = string.Empty }));

        var ex = await Assert.ThrowsAsync<AppException>(() => validator.ValidateAsync("any-token"));

        Assert.Equal(ErrorCodes.Unauthorized, ex.Code);
    }

    private static async Task<string> DevLoginTokenAsync(HttpClient client, string email)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(email));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(body);
        return body.Data.AccessToken;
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

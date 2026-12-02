using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Students.Dtos;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Features.Bookings;
using FBus.Tests.Infrastructure;

namespace FBus.Tests.Features.Students;

[Collection(PostgresCollection.Name)]
public sealed class StudentsSearchIntegrationTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task Search_WithoutTokenOrInvalidToken_Returns401()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var anonymous = await client.GetAsync("/api/v1/admin/students?search=ab");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AssertErrorEnvelopeAsync(anonymous, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        var bad = await client.GetAsync("/api/v1/admin/students?search=ab");
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task Search_NonAdmin_Returns403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role, "x");
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, user);

        var response = await client.GetAsync("/api/v1/admin/students?search=ab");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task Search_ByEmailNameOrStudentCode_IsCaseInsensitiveAndReturnsAllFields()
    {
        var token = Token();
        var banned = new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var student = await SeedUserAsync(
            UserRole.STUDENT, token, fullName: $"Nguyễn Văn {token}", studentCode: $"SE{token}".ToUpperInvariant(), bannedUntil: banned);
        using var client = await LoginAdminAsync();

        foreach (var term in new[]
                 {
                     token.ToUpperInvariant(),               // email (chữ thường) tìm bằng chữ hoa
                     $"nguyễn văn {token}".ToUpperInvariant(), // họ tên
                     $"se{token}",                            // mã sinh viên bằng chữ thường
                 })
        {
            var items = await SearchAsync(client, term);

            var item = Assert.Single(items);
            Assert.Equal(
                (student.Id, $"Nguyễn Văn {token}", student.Email, student.StudentCode, (DateTimeOffset?)banned),
                (item.Id, item.FullName, item.Email, item.StudentCode, item.BookingBannedUntil));
        }
    }

    [Fact]
    public async Task Search_OnlyReturnsStudents_NotAdminsOrCoordinators()
    {
        var token = Token();
        var student = await SeedUserAsync(UserRole.STUDENT, token, fullName: $"Zed {token} Student");
        await SeedUserAsync(UserRole.ADMIN, token, fullName: $"Zed {token} Admin");
        await SeedUserAsync(UserRole.COORDINATOR, token, fullName: $"Zed {token} Coordinator");
        using var client = await LoginAdminAsync();

        var items = await SearchAsync(client, token);

        Assert.Equal(student.Id, Assert.Single(items).Id);
    }

    [Fact]
    public async Task Search_ReturnsAtMost20OrderedByFullName()
    {
        var token = Token();
        for (var i = 25; i >= 1; i--)
        {
            await SeedUserAsync(UserRole.STUDENT, $"{token}{i:D2}", fullName: $"Sv {token} {i:D2}");
        }

        using var client = await LoginAdminAsync();

        var items = await SearchAsync(client, token);

        Assert.Equal(20, items.Count);
        Assert.Equal(
            Enumerable.Range(1, 20).Select(i => $"Sv {token} {i:D2}"),
            items.Select(i => i.FullName));
    }

    [Fact]
    public async Task Search_LikeWildcardsAreTreatedLiterally()
    {
        var token = Token();
        var literal = await SeedUserAsync(UserRole.STUDENT, token, fullName: $"Pct {token} 50%_off");
        await SeedUserAsync(UserRole.STUDENT, token + "b", fullName: $"Pct {token} 50xxoff");
        using var client = await LoginAdminAsync();

        var items = await SearchAsync(client, $"{token} 50%_off");

        Assert.Equal(literal.Id, Assert.Single(items).Id);
        Assert.Empty(await SearchAsync(client, "%%"));
    }

    [Fact]
    public async Task Search_NoMatch_ReturnsEmptyList()
    {
        using var client = await LoginAdminAsync();

        Assert.Empty(await SearchAsync(client, $"khong-ton-tai-{Token()}"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    [InlineData(" a ")]
    public async Task Search_MissingOrTooShort_Returns400ValidationError(string search)
    {
        using var client = await LoginAdminAsync();

        var withValue = await client.GetAsync($"/api/v1/admin/students?search={Uri.EscapeDataString(search)}");
        var withoutParam = await client.GetAsync("/api/v1/admin/students");

        foreach (var response in new[] { withValue, withoutParam })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
        }
    }

    private async Task<HttpClient> LoginAdminAsync()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN, "adm");
        var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        return await LoginAsync(factory, admin);
    }

    private static async Task<IReadOnlyList<StudentSearchItemDto>> SearchAsync(HttpClient client, string term)
    {
        var response = await client.GetAsync($"/api/v1/admin/students?search={Uri.EscapeDataString(term)}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<List<StudentSearchItemDto>>>(JsonOptions))!.Data;
    }

    private static async Task<HttpClient> LoginAsync(BookingsWebApplicationFactory factory, User user)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(user.Email));
        response.EnsureSuccessStatusCode();
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", envelope!.Data.AccessToken);
        return client;
    }

    private static async Task AssertErrorEnvelopeAsync(HttpResponseMessage response, string expectedCode)
    {
        var envelope = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.False(envelope.Success);
        Assert.Equal(expectedCode, envelope.Error.Code);
        Assert.False(string.IsNullOrWhiteSpace(envelope.Error.Message));
    }

    // Từ khóa riêng cho mỗi test để không lẫn với user của test khác trong DB dùng chung.
    private static string Token() => $"q{Guid.NewGuid():N}"[..13];

    private async Task<User> SeedUserAsync(
        UserRole role,
        string emailTag,
        string? fullName = null,
        string? studentCode = null,
        DateTimeOffset? bannedUntil = null)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{emailTag}-{Guid.NewGuid():N}@fpt.edu.vn".ToLowerInvariant(),
            FullName = fullName ?? $"Search Test {role}",
            Role = role,
            StudentCode = studentCode,
            BookingBannedUntil = bannedUntil,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}

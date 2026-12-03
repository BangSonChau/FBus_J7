using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Violations.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Violations;

[Collection(PostgresCollection.Name)]
public sealed class ViolationsIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task ViolationsEndpoints_WithoutToken_Return401Unauthorized()
    {
        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        var studentId = Guid.NewGuid();

        var getRes = await client.GetAsync($"/api/v1/admin/students/{studentId}/violations");
        Assert.Equal(HttpStatusCode.Unauthorized, getRes.StatusCode);
        await AssertErrorEnvelopeAsync(getRes, ErrorCodes.Unauthorized);

        var postRes = await client.PostAsJsonAsync(
            $"/api/v1/admin/students/{studentId}/unban",
            new UnbanStudentRequest { Reason = "Khiếu nại hợp lệ" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, postRes.StatusCode);
        await AssertErrorEnvelopeAsync(postRes, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task ViolationsEndpoints_NonAdminRole_Return403ForbiddenRole(UserRole role)
    {
        var actor = await SeedUserAsync(role);
        var student = await SeedUserAsync(UserRole.STUDENT);

        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, actor.Email));

        var getRes = await client.GetAsync($"/api/v1/admin/students/{student.Id}/violations");
        Assert.Equal(HttpStatusCode.Forbidden, getRes.StatusCode);
        await AssertErrorEnvelopeAsync(getRes, ErrorCodes.ForbiddenRole);

        var postRes = await client.PostAsJsonAsync(
            $"/api/v1/admin/students/{student.Id}/unban",
            new UnbanStudentRequest { Reason = "Không có quyền" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, postRes.StatusCode);
        await AssertErrorEnvelopeAsync(postRes, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task ViolationsEndpoints_NotFoundOrNonStudentUser_Return404ResourceNotFound()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);

        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        foreach (var targetId in new[] { Guid.NewGuid(), coordinator.Id, admin.Id })
        {
            var getRes = await client.GetAsync($"/api/v1/admin/students/{targetId}/violations");
            Assert.Equal(HttpStatusCode.NotFound, getRes.StatusCode);
            await AssertErrorEnvelopeAsync(getRes, ErrorCodes.ResourceNotFound);

            var postRes = await client.PostAsJsonAsync(
                $"/api/v1/admin/students/{targetId}/unban",
                new UnbanStudentRequest { Reason = "Kiểm tra user không phải student" },
                JsonOptions);
            Assert.Equal(HttpStatusCode.NotFound, postRes.StatusCode);
            await AssertErrorEnvelopeAsync(postRes, ErrorCodes.ResourceNotFound);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UnbanStudent_MissingOrBlankReason_Returns400ValidationError(string? reason)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);

        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/students/{student.Id}/unban",
            new UnbanStudentRequest { Reason = reason },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task UnbanStudent_ReasonTooLong_Returns400ValidationError()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);

        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.PostAsJsonAsync(
            $"/api/v1/admin/students/{student.Id}/unban",
            new UnbanStudentRequest { Reason = new string('u', 501) },
            JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task GetStudentViolations_ReturnsOnlyTargetStudentViolationsSortedNewestFirst()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var bannedUntil = new DateTimeOffset(2027, 7, 10, 12, 0, 0, TimeSpan.Zero);
        var student = await SeedUserAsync(UserRole.STUDENT, studentCode: $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant(), bookingBannedUntil: bannedUntil);
        var otherStudent = await SeedUserAsync(UserRole.STUDENT);

        var trip1 = await SeedTripAsync(admin.Id, new DateOnly(2027, 7, 1));
        var trip2 = await SeedTripAsync(admin.Id, new DateOnly(2027, 7, 2));

        var b1 = await SeedNoShowBookingAndViolationAsync(trip1, student.Id, new DateTimeOffset(2027, 7, 1, 9, 0, 0, TimeSpan.Zero));
        var b2 = await SeedNoShowBookingAndViolationAsync(trip2, student.Id, new DateTimeOffset(2027, 7, 2, 9, 0, 0, TimeSpan.Zero));
        await SeedNoShowBookingAndViolationAsync(trip1, otherStudent.Id, new DateTimeOffset(2027, 7, 3, 9, 0, 0, TimeSpan.Zero));

        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.GetAsync($"/api/v1/admin/students/{student.Id}/violations");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<StudentViolationsResponse>>(JsonOptions);
        Assert.NotNull(body);
        Assert.True(body.Success);

        var data = body.Data;
        Assert.Equal(student.Id, data.StudentId);
        Assert.Equal(student.FullName, data.FullName);
        Assert.Equal(student.StudentCode, data.StudentCode);
        Assert.Equal(bannedUntil, data.BookingBannedUntil);
        Assert.Equal(2, data.Violations.Count);

        // Mới nhất trước: b2 (07-02) trước b1 (07-01)
        Assert.Equal(b2.Id, data.Violations[0].BookingId);
        Assert.Equal(trip2.Id, data.Violations[0].TripId);
        Assert.Equal(trip2.TripCode, data.Violations[0].TripCode);

        Assert.Equal(b1.Id, data.Violations[1].BookingId);
        Assert.Equal(trip1.Id, data.Violations[1].TripId);
        Assert.Equal(trip1.TripCode, data.Violations[1].TripCode);
    }

    [Fact]
    public async Task UnbanStudent_ClearsBanIsIdempotentKeepsViolationsAndAllowsBookingAgain()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var now = new DateTimeOffset(2027, 7, 5, 8, 0, 0, VietnamOffset);
        var student = await SeedUserAsync(
            UserRole.STUDENT,
            bookingBannedUntil: now.AddDays(7).ToUniversalTime());

        var pastTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 7, 1));
        await SeedNoShowBookingAndViolationAsync(pastTrip, student.Id, now.AddDays(-1).ToUniversalTime());

        var openTrip = await SeedTripAsync(admin.Id, new DateOnly(2027, 7, 8));

        await using var factory = new ViolationsWebApplicationFactory(_postgres.ConnectionString);
        factory.TimeProvider.SetUtcNow(now.ToUniversalTime());

        using var studentClient = factory.CreateClient();
        studentClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(studentClient, student.Email));

        // Trước khi gỡ khóa: đặt chỗ bị 403 BOOKING_BANNED
        var bannedAttempt = await studentClient.PostAsJsonAsync(
            $"/api/v1/trips/{openTrip.Id}/bookings",
            new CreateBookingRequest(false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, bannedAttempt.StatusCode);
        await AssertErrorEnvelopeAsync(bannedAttempt, ErrorCodes.BookingBanned);

        using var adminClient = factory.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(adminClient, admin.Email));

        // Gỡ khóa lần 1
        var unbanRes1 = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/students/{student.Id}/unban",
            new UnbanStudentRequest { Reason = "Sinh viên có giấy xác nhận sự cố y tế" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, unbanRes1.StatusCode);
        var body1 = await unbanRes1.Content.ReadFromJsonAsync<ApiResponse<UnbanStudentResponse>>(JsonOptions);
        Assert.NotNull(body1);
        Assert.Equal(student.Id, body1.Data.StudentId);
        Assert.Null(body1.Data.BookingBannedUntil);

        // Gỡ khóa lần 2 (đã gỡ trước đó): idempotent vẫn trả 200
        var unbanRes2 = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/students/{student.Id}/unban",
            new UnbanStudentRequest { Reason = "Xác nhận lại khiếu nại" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, unbanRes2.StatusCode);
        var body2 = await unbanRes2.Content.ReadFromJsonAsync<ApiResponse<UnbanStudentResponse>>(JsonOptions);
        Assert.NotNull(body2);
        Assert.Null(body2.Data.BookingBannedUntil);

        // Không xóa bản ghi NoShowViolation
        await using (var db = _postgres.CreateDbContext())
        {
            var savedStudent = await db.Users.SingleAsync(u => u.Id == student.Id);
            Assert.Null(savedStudent.BookingBannedUntil);
            Assert.Equal(1, await db.NoShowViolations.CountAsync(v => v.StudentId == student.Id));
        }

        // Sau khi gỡ khóa: sinh viên đặt chỗ lại thành công
        var unbannedAttempt = await studentClient.PostAsJsonAsync(
            $"/api/v1/trips/{openTrip.Id}/bookings",
            new CreateBookingRequest(false),
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, unbannedAttempt.StatusCode);
    }

    private async Task<User> SeedUserAsync(
        UserRole role,
        string? studentCode = null,
        DateTimeOffset? bookingBannedUntil = null)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"violations.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"User {role}",
            StudentCode = studentCode,
            Role = role,
            BookingBannedUntil = bookingBannedUntil,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync(Guid creatorId, DateOnly serviceDate)
    {
        var departureLocal = new DateTimeOffset(serviceDate.ToDateTime(new TimeOnly(6, 15)), VietnamOffset);
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{serviceDate:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            ServiceDate = serviceDate,
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = StopConfiguration.KtxDhqgId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = departureLocal.ToUniversalTime(),
            Capacity = 40,
            AvailableSeats = 40,
            NextQueueSeq = 1,
            Status = TripStatus.OPEN,
            CreatedBy = creatorId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Booking> SeedNoShowBookingAndViolationAsync(
        Trip trip,
        Guid studentId,
        DateTimeOffset occurredAtUtc)
    {
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = BookingStatus.NO_SHOW,
            CreatedAt = occurredAtUtc.AddDays(-1),
            UpdatedAt = occurredAtUtc,
        };

        var violation = new NoShowViolation
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            BookingId = booking.Id,
            TripId = trip.Id,
            OccurredAt = occurredAtUtc,
        };

        await using var db = _postgres.CreateDbContext();
        db.Bookings.Add(booking);
        db.NoShowViolations.Add(violation);
        await db.SaveChangesAsync();
        return booking;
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
        var raw = await response.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(raw);
        var root = raw.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        var error = root.GetProperty("error");
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
    }
}

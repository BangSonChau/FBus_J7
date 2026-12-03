using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Notifications.Dtos;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Features.Bookings;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Notifications;

[Collection(PostgresCollection.Name)]
public sealed class NotificationsIntegrationTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly DateTimeOffset BaseTime = new(2029, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task Notifications_WithoutTokenOrInvalidToken_Return401Unauthorized()
    {
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        foreach (var send in new Func<HttpClient, Task<HttpResponseMessage>>[]
                 {
                     c => c.GetAsync("/api/v1/notifications/my"),
                     c => c.PatchAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null),
                     c => c.PostAsync("/api/v1/notifications/read-all", null),
                 })
        {
            var anonymous = await send(client);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            await AssertErrorEnvelopeAsync(anonymous, ErrorCodes.Unauthorized);
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        var bad = await client.GetAsync("/api/v1/notifications/my");
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        await AssertErrorEnvelopeAsync(bad, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task GetMy_AnyRole_ReturnsOnlyOwnNotificationsNewestFirstWithAllFields(UserRole role)
    {
        var me = await SeedUserAsync(role);
        var other = await SeedUserAsync(UserRole.STUDENT);
        var trip = await SeedTripAsync();
        var oldest = await SeedNotificationAsync(me.Id, BaseTime, isRead: true);
        var newest = await SeedNotificationAsync(me.Id, BaseTime.AddHours(2), relatedTripId: trip.Id);
        var middle = await SeedNotificationAsync(me.Id, BaseTime.AddHours(1));
        await SeedNotificationAsync(other.Id, BaseTime.AddHours(3));
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        var response = await client.GetAsync("/api/v1/notifications/my");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<NotificationListResponse>>(JsonOptions))!.Data;
        Assert.Equal(new[] { newest.Id, middle.Id, oldest.Id }, data.Items.Select(i => i.Id));
        Assert.Equal(2, data.UnreadCount);
        var first = data.Items[0];
        Assert.Equal((NotificationType.WAITLIST_PROMOTED, "Tiêu đề", "Nội dung", trip.Id, false),
            (first.Type, first.Title, first.Message, first.RelatedTripId, first.IsRead));
        Assert.Equal(newest.CreatedAt, first.CreatedAt);
        Assert.True(data.Items[2].IsRead);
    }

    [Fact]
    public async Task GetMy_UnreadOnly_FiltersListButUnreadCountStaysTotal()
    {
        var me = await SeedUserAsync(UserRole.STUDENT);
        await SeedNotificationAsync(me.Id, BaseTime, isRead: true);
        var unread1 = await SeedNotificationAsync(me.Id, BaseTime.AddHours(1));
        var unread2 = await SeedNotificationAsync(me.Id, BaseTime.AddHours(2));
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        var response = await client.GetAsync("/api/v1/notifications/my?unreadOnly=true");

        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<NotificationListResponse>>(JsonOptions))!.Data;
        Assert.Equal(new[] { unread2.Id, unread1.Id }, data.Items.Select(i => i.Id));
        Assert.Equal(2, data.UnreadCount);
    }

    [Fact]
    public async Task GetMy_NoNotifications_ReturnsEmptyList()
    {
        var me = await SeedUserAsync(UserRole.STUDENT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        var response = await client.GetAsync("/api/v1/notifications/my");

        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<NotificationListResponse>>(JsonOptions))!.Data;
        Assert.Empty(data.Items);
        Assert.Equal(0, data.UnreadCount);
    }

    [Fact]
    public async Task GetMy_InvalidUnreadOnly_Returns400ValidationError()
    {
        var me = await SeedUserAsync(UserRole.STUDENT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        var response = await client.GetAsync("/api/v1/notifications/my?unreadOnly=maybe");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task MarkRead_OwnNotification_SetsIsReadAndIsIdempotent()
    {
        var me = await SeedUserAsync(UserRole.STUDENT);
        var notification = await SeedNotificationAsync(me.Id, BaseTime);
        var untouched = await SeedNotificationAsync(me.Id, BaseTime.AddHours(1));
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        for (var i = 0; i < 2; i++)
        {
            var response = await client.PatchAsync($"/api/v1/notifications/{notification.Id}/read", null);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var data = (await response.Content.ReadFromJsonAsync<ApiResponse<NotificationResponse>>(JsonOptions))!.Data;
            Assert.Equal(notification.Id, data.Id);
            Assert.True(data.IsRead);
        }

        await using var db = _postgres.CreateDbContext();
        Assert.True((await db.Notifications.SingleAsync(n => n.Id == notification.Id)).IsRead);
        Assert.False((await db.Notifications.SingleAsync(n => n.Id == untouched.Id)).IsRead);
    }

    [Fact]
    public async Task MarkRead_OtherUsersNotification_Returns403AndKeepsUnread()
    {
        var owner = await SeedUserAsync(UserRole.STUDENT);
        var intruder = await SeedUserAsync(UserRole.STUDENT);
        var notification = await SeedNotificationAsync(owner.Id, BaseTime);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, intruder);

        var response = await client.PatchAsync($"/api/v1/notifications/{notification.Id}/read", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
        await using var db = _postgres.CreateDbContext();
        Assert.False((await db.Notifications.SingleAsync(n => n.Id == notification.Id)).IsRead);
    }

    [Fact]
    public async Task MarkRead_UnknownNotification_Returns404ResourceNotFound()
    {
        var me = await SeedUserAsync(UserRole.STUDENT);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        var response = await client.PatchAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task ReadAll_MarksOnlyCallersNotifications()
    {
        var me = await SeedUserAsync(UserRole.STUDENT);
        var other = await SeedUserAsync(UserRole.STUDENT);
        var mine1 = await SeedNotificationAsync(me.Id, BaseTime);
        var mine2 = await SeedNotificationAsync(me.Id, BaseTime.AddHours(1));
        var theirs = await SeedNotificationAsync(other.Id, BaseTime);
        await using var factory = new BookingsWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, me);

        var response = await client.PostAsync("/api/v1/notifications/read-all", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<ReadAllResponse>>(JsonOptions))!.Data;
        Assert.Equal(0, data.UnreadCount);
        await using var db = _postgres.CreateDbContext();
        Assert.True((await db.Notifications.SingleAsync(n => n.Id == mine1.Id)).IsRead);
        Assert.True((await db.Notifications.SingleAsync(n => n.Id == mine2.Id)).IsRead);
        Assert.False((await db.Notifications.SingleAsync(n => n.Id == theirs.Id)).IsRead);

        var after = await client.GetAsync("/api/v1/notifications/my?unreadOnly=true");
        var list = (await after.Content.ReadFromJsonAsync<ApiResponse<NotificationListResponse>>(JsonOptions))!.Data;
        Assert.Empty(list.Items);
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

    private async Task<User> SeedUserAsync(UserRole role)
    {
        await using var db = _postgres.CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = $"Noti Test {role}",
            Role = role,
            StudentCode = role == UserRole.STUDENT ? $"SE{Guid.NewGuid():N}"[..16].ToUpperInvariant() : null,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync()
    {
        await using var db = _postgres.CreateDbContext();
        var admin = new User
        {
            Id = Guid.NewGuid(),
            Email = $"admin-{Guid.NewGuid():N}@fpt.edu.vn",
            FullName = "Noti Test Admin",
            Role = UserRole.ADMIN,
        };
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = new DateOnly(2029, 1, 5),
            SlotKey = "SLOT_1_MORNING",
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = FBus.Api.Infrastructure.Configurations.StopConfiguration.VinhomesId,
            DestinationStopId = FBus.Api.Infrastructure.Configurations.StopConfiguration.FptuHcmId,
            DepartureTime = new DateTimeOffset(2029, 1, 5, 6, 0, 0, TimeSpan.FromHours(7)).ToUniversalTime(),
            Capacity = 45,
            AvailableSeats = 45,
            Status = TripStatus.OPEN,
            CreatedBy = admin.Id,
        };
        db.Users.Add(admin);
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Notification> SeedNotificationAsync(
        Guid userId, DateTimeOffset createdAt, bool isRead = false, Guid? relatedTripId = null)
    {
        await using var db = _postgres.CreateDbContext();
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = NotificationType.WAITLIST_PROMOTED,
            Title = "Tiêu đề",
            Message = "Nội dung",
            RelatedTripId = relatedTripId,
            IsRead = isRead,
            CreatedAt = createdAt,
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();
        return notification;
    }
}

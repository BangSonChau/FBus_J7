using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Stops.Dtos;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Stops;

[Collection(PostgresCollection.Name)]
public sealed class StopsIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;
    private readonly List<Guid> _createdStopIds = [];
    private readonly List<Guid> _createdTripIds = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_createdStopIds.Count == 0)
        {
            return;
        }

        await using var db = _postgres.CreateDbContext();
        // FK Restrict: gỡ thông báo → vé → chuyến trước khi xóa trạm.
        await db.Notifications.Where(n => n.RelatedTripId != null && _createdTripIds.Contains(n.RelatedTripId.Value)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _createdTripIds.Contains(b.TripId)).ExecuteDeleteAsync();
        await db.Trips.Where(t => _createdTripIds.Contains(t.Id)).ExecuteDeleteAsync();
        await db.StopRoutes.Where(sr => _createdStopIds.Contains(sr.StopId)).ExecuteDeleteAsync();
        await db.Stops.Where(s => _createdStopIds.Contains(s.Id)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task GetStops_WithoutToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/stops");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task GetStops_AllAuthenticatedRoles_ReturnsActiveStopsOnlyByDefault(UserRole role)
    {
        var user = await SeedUserAsync(role);
        var activeStop = await SeedCustomStopAsync(isActive: true);
        var inactiveStop = await SeedCustomStopAsync(isActive: false);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, user.Email);

        var response = await client.GetAsync("/api/v1/stops");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(JsonOptions);
        Assert.NotNull(body);
        Assert.True(body.Success);

        var codes = body.Data.Select(s => s.Code).ToHashSet();
        Assert.Contains("FPTU_HCM", codes);
        Assert.Contains("VINHOMES", codes);
        Assert.Contains("KTX_DHQG", codes);
        Assert.Contains("DH_GTVT", codes);
        Assert.Contains(activeStop.Code, codes);
        Assert.DoesNotContain(inactiveStop.Code, codes);
        Assert.All(body.Data, s => Assert.True(s.IsActive));
    }

    [Fact]
    public async Task GetStops_IncludeInactiveTrue_OnlyAdminReceivesInactiveStops()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var coordinator = await SeedUserAsync(UserRole.COORDINATOR);
        var inactiveStop = await SeedCustomStopAsync(isActive: false);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        // STUDENT truyền includeInactive=true vẫn không thấy trạm inactive
        await AuthenticateAsync(client, student.Email);
        var studentRes = await client.GetFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(
            "/api/v1/stops?includeInactive=true",
            JsonOptions);
        Assert.NotNull(studentRes);
        Assert.DoesNotContain(studentRes.Data, s => s.Id == inactiveStop.Id);

        // COORDINATOR truyền includeInactive=true vẫn không thấy trạm inactive
        await AuthenticateAsync(client, coordinator.Email);
        var coordRes = await client.GetFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(
            "/api/v1/stops?includeInactive=true",
            JsonOptions);
        Assert.NotNull(coordRes);
        Assert.DoesNotContain(coordRes.Data, s => s.Id == inactiveStop.Id);

        // ADMIN truyền includeInactive=true nhận cả trạm inactive để quản trị/bật lại
        await AuthenticateAsync(client, admin.Email);
        var adminRes = await client.GetFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(
            "/api/v1/stops?includeInactive=true",
            JsonOptions);
        Assert.NotNull(adminRes);
        Assert.Contains(adminRes.Data, s => s.Id == inactiveStop.Id && !s.IsActive);
    }

    [Fact]
    public async Task CreateStop_ValidRequestByAdmin_Returns201CreatedAndNormalizesCode()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var rawCode = $"  st_{Guid.NewGuid():N}"[..16];

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest(rawCode, "  Trạm Suối Tiên  ", "  Xa lộ Hà Nội, TP. Thủ Đức  ", false));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(body);
        _createdStopIds.Add(body.Data.Id);
        Assert.True(body.Success);
        Assert.Equal(rawCode.Trim().ToUpperInvariant(), body.Data.Code);
        Assert.Equal("Trạm Suối Tiên", body.Data.Name);
        Assert.Equal("Xa lộ Hà Nội, TP. Thủ Đức", body.Data.Address);
        Assert.False(body.Data.IsCampus);
        Assert.True(body.Data.IsActive);

        await using var db = _postgres.CreateDbContext();
        var saved = await db.Stops.SingleAsync(s => s.Id == body.Data.Id);
        Assert.Equal(rawCode.Trim().ToUpperInvariant(), saved.Code);
    }

    [Fact]
    public async Task CreateStop_DuplicateCodeCaseInsensitive_Returns400ValidationErrorEnvelope()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest("vinhomes", "Trạm trùng mã", null, false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData("", "Tên hợp lệ", null)]
    [InlineData("   ", "Tên hợp lệ", null)]
    [InlineData("CODE_QUA_DAI_VUOT_30_KY_TU_12345", "Tên hợp lệ", null)]
    [InlineData("VALID_CODE_1", "", null)]
    [InlineData("VALID_CODE_2", "   ", null)]
    public async Task CreateStop_MissingOrInvalidFields_Returns400ValidationErrorEnvelope(
        string code,
        string name,
        string? address)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new { code, name, address, isCampus = false });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateStop_NameOrAddressTooLong_Returns400ValidationErrorEnvelope()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var longNameRes = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest($"LN_{Guid.NewGuid():N}"[..14], new string('A', 151), null, false));
        Assert.Equal(HttpStatusCode.BadRequest, longNameRes.StatusCode);
        await AssertErrorEnvelopeAsync(longNameRes, ErrorCodes.ValidationError);

        var longAddressRes = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest($"LA_{Guid.NewGuid():N}"[..14], "Tên hợp lệ", new string('B', 256), false));
        Assert.Equal(HttpStatusCode.BadRequest, longAddressRes.StatusCode);
        await AssertErrorEnvelopeAsync(longAddressRes, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task CreateStop_CalledByNonAdmin_Returns403ForbiddenRoleEnvelope(UserRole role)
    {
        var user = await SeedUserAsync(role);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, user.Email);

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest($"NA_{Guid.NewGuid():N}"[..14], "Trạm thử", null, false));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task UpdateStop_PartialUpdateByAdmin_UpdatesFieldsAndTogglesIsActive()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        // 1. Sửa tên & địa chỉ
        var renameRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(Name: "  Trạm Đã Đổi Tên  ", Address: "  Số 1 Đường Mới  "));
        Assert.Equal(HttpStatusCode.OK, renameRes.StatusCode);
        var renamed = await renameRes.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(renamed);
        Assert.Equal("Trạm Đã Đổi Tên", renamed.Data.Name);
        Assert.Equal("Số 1 Đường Mới", renamed.Data.Address);
        Assert.True(renamed.Data.IsActive);

        // 2. Chỉ tắt isActive (giữ nguyên tên & địa chỉ)
        var disableRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(IsActive: false));
        Assert.Equal(HttpStatusCode.OK, disableRes.StatusCode);
        var disabled = await disableRes.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(disabled);
        Assert.Equal("Trạm Đã Đổi Tên", disabled.Data.Name);
        Assert.Equal("Số 1 Đường Mới", disabled.Data.Address);
        Assert.False(disabled.Data.IsActive);

        // 3. Xóa địa chỉ về rỗng -> null & bật lại isActive
        var clearAddrRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(Address: "   ", IsActive: true));
        Assert.Equal(HttpStatusCode.OK, clearAddrRes.StatusCode);
        var cleared = await clearAddrRes.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(cleared);
        Assert.Null(cleared.Data.Address);
        Assert.True(cleared.Data.IsActive);
    }

    [Fact]
    public async Task UpdateStop_NonExistentId_Returns404ResourceNotFoundEnvelope()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{Guid.NewGuid()}",
            new UpdateStopRequest(Name: "Không tồn tại"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ResourceNotFound);
    }

    [Fact]
    public async Task UpdateStop_InvalidNameOrInvalidGuid_Returns400ValidationErrorEnvelope()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var whitespaceNameRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(Name: "   "));
        Assert.Equal(HttpStatusCode.BadRequest, whitespaceNameRes.StatusCode);
        await AssertErrorEnvelopeAsync(whitespaceNameRes, ErrorCodes.ValidationError);

        var badGuidRes = await client.PatchAsJsonAsync(
            "/api/v1/admin/stops/not-a-guid",
            new UpdateStopRequest(Name: "Tên mới"));
        Assert.Equal(HttpStatusCode.BadRequest, badGuidRes.StatusCode);
        await AssertErrorEnvelopeAsync(badGuidRes, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task UpdateStop_CalledByNonAdmin_Returns403ForbiddenRoleEnvelope(UserRole role)
    {
        var user = await SeedUserAsync(role);
        var stop = await SeedCustomStopAsync(isActive: true);

        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, user.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(IsActive: false));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ForbiddenRole);
    }

    // ---------- BR-04 / BR-18: guard tắt & sửa trạm ----------

    [Fact]
    public async Task UpdateStop_DisableCampusStop_Returns409()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{StopConfiguration.FptuHcmId}", new UpdateStopRequest(IsActive: false));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
        await using var db = _postgres.CreateDbContext();
        Assert.True((await db.Stops.SingleAsync(s => s.Id == StopConfiguration.FptuHcmId)).IsActive);
    }

    [Theory]
    [InlineData(TripStatus.DRAFT)]
    [InlineData(TripStatus.OPEN)]
    [InlineData(TripStatus.LOCKED)]
    [InlineData(TripStatus.BOARDING)]
    public async Task UpdateStop_DisableStopWithUnfinishedTrip_Returns409(TripStatus status)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        await SeedTripAsync(admin.Id, origin: stop.Id, destination: StopConfiguration.FptuHcmId, status);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync($"/api/v1/admin/stops/{stop.Id}", new UpdateStopRequest(IsActive: false));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
        await using var db = _postgres.CreateDbContext();
        Assert.True((await db.Stops.SingleAsync(s => s.Id == stop.Id)).IsActive);
    }

    [Fact]
    public async Task UpdateStop_DisableStop_AsDestinationOnly_Returns409()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        await SeedTripAsync(admin.Id, origin: StopConfiguration.FptuHcmId, destination: stop.Id, TripStatus.OPEN);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync($"/api/v1/admin/stops/{stop.Id}", new UpdateStopRequest(IsActive: false));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
    }

    [Fact]
    public async Task UpdateStop_DisableStopWithOnlyCompletedOrCancelledTrips_Succeeds()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.COMPLETED);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.CANCELLED);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync($"/api/v1/admin/stops/{stop.Id}", new UpdateStopRequest(IsActive: false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(body);
        Assert.False(body.Data.IsActive);
    }

    [Theory]
    [InlineData(TripStatus.LOCKED, true)]
    [InlineData(TripStatus.BOARDING, true)]
    [InlineData(TripStatus.LOCKED, false)]
    [InlineData(TripStatus.BOARDING, false)]
    public async Task UpdateStop_RenameOrReaddressWithLockedOrBoardingTrip_Returns409(TripStatus status, bool rename)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, status);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);
        var request = rename ? new UpdateStopRequest(Name: "Tên mới khác") : new UpdateStopRequest(Address: "Địa chỉ mới khác");

        var response = await client.PatchAsJsonAsync($"/api/v1/admin/stops/{stop.Id}", request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.InvalidStateTransition);
        await using var db = _postgres.CreateDbContext();
        var unchanged = await db.Stops.SingleAsync(s => s.Id == stop.Id);
        Assert.Equal("Trạm kiểm thử", unchanged.Name);
        Assert.Equal("Địa chỉ kiểm thử", unchanged.Address);
    }

    [Fact]
    public async Task UpdateStop_RenameWithOpenTrip_SucceedsAndSendsOneStopInfoUpdatedPerActiveBooking()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        var openTrip = await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.OPEN);
        var confirmed = await SeedUserAsync(UserRole.STUDENT);
        var waitlisted = await SeedUserAsync(UserRole.STUDENT);
        var cancelled = await SeedUserAsync(UserRole.STUDENT);
        var confirmedBooking = await SeedBookingAsync(openTrip, confirmed.Id, BookingStatus.CONFIRMED);
        var waitlistedBooking = await SeedBookingAsync(openTrip, waitlisted.Id, BookingStatus.WAITLISTED);
        await SeedBookingAsync(openTrip, cancelled.Id, BookingStatus.CANCELLED);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}", new UpdateStopRequest(Name: "Cổng mới", Address: "Số 9 Đường Mới"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        var notifications = await db.Notifications.Where(n => n.RelatedTripId == openTrip.Id).ToListAsync();
        Assert.Equal(2, notifications.Count);
        Assert.All(notifications, n => Assert.Equal(NotificationType.STOP_INFO_UPDATED, n.Type));
        Assert.Equal(
            new[] { confirmedBooking.Id, waitlistedBooking.Id }.Order(),
            notifications.Select(n => n.RelatedBookingId!.Value).Order());
        Assert.Equal(
            new[] { confirmed.Id, waitlisted.Id }.Order(),
            notifications.Select(n => n.UserId).Order());
        Assert.All(notifications, n => Assert.Contains("Cổng mới", n.Message));
    }

    [Fact]
    public async Task UpdateStop_RenameWithDraftTripOnly_SucceedsWithoutNotification()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        var draft = await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.DRAFT);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync($"/api/v1/admin/stops/{stop.Id}", new UpdateStopRequest(Name: "Tên mới cho nháp"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        Assert.Empty(await db.Notifications.Where(n => n.RelatedTripId == draft.Id).ToListAsync());
    }

    [Fact]
    public async Task UpdateStop_SameValuesSent_NoNotification_EvenWithLockedTrip()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        var openTrip = await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.OPEN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        await SeedBookingAsync(openTrip, student.Id, BookingStatus.CONFIRMED);
        // Trong Postgres có thêm chuyến LOCKED: gửi lại đúng giá trị cũ không bị coi là "sửa".
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.LOCKED);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}", new UpdateStopRequest(Name: "  Trạm kiểm thử ", Address: "Địa chỉ kiểm thử"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        Assert.Empty(await db.Notifications.Where(n => n.RelatedTripId == openTrip.Id).ToListAsync());
    }

    [Fact]
    public async Task GetStops_AdminSeesActiveTripCount_OthersDoNot()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var stop = await SeedCustomStopAsync(isActive: true);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.DRAFT);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.OPEN);
        await SeedTripAsync(admin.Id, StopConfiguration.FptuHcmId, stop.Id, TripStatus.BOARDING);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.COMPLETED);
        await SeedTripAsync(admin.Id, stop.Id, StopConfiguration.FptuHcmId, TripStatus.CANCELLED);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);

        using var adminClient = factory.CreateClient();
        await AuthenticateAsync(adminClient, admin.Email);
        var adminBody = await (await adminClient.GetAsync("/api/v1/stops"))
            .Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(JsonOptions);
        Assert.NotNull(adminBody);
        Assert.Equal(3, adminBody.Data.Single(s => s.Id == stop.Id).ActiveTripCount);

        using var studentClient = factory.CreateClient();
        await AuthenticateAsync(studentClient, student.Email);
        var studentBody = await (await studentClient.GetAsync("/api/v1/stops"))
            .Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(JsonOptions);
        Assert.NotNull(studentBody);
        Assert.All(studentBody.Data, s => Assert.Null(s.ActiveTripCount)); // không lộ số chuyến (kể cả DRAFT) cho người ngoài Admin
    }

    [Fact]
    public async Task CreateStop_WithCoordinates_ReturnsThem()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var code = $"CRD_{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest(code, "Trạm có tọa độ", "Thủ Đức", false, 10.8412, 106.8098));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(body);
        _createdStopIds.Add(body.Data.Id);
        Assert.Equal(10.8412, body.Data.Latitude);
        Assert.Equal(106.8098, body.Data.Longitude);
    }

    [Fact]
    public async Task CreateStop_OnlyLatitude_Returns400()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var code = $"ONE_{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PostAsJsonAsync(
            "/api/v1/admin/stops",
            new CreateStopRequest(code, "Trạm thiếu kinh độ", null, false, 10.8412, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(-91, 106.8)]
    [InlineData(91, 106.8)]
    [InlineData(10.8, -181)]
    [InlineData(10.8, 181)]
    public async Task UpdateStop_CoordinatesOutOfRange_Returns400(double latitude, double longitude)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(Latitude: latitude, Longitude: longitude));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task UpdateStop_ChangedCoordinates_DeletesStaleRoute()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true, latitude: 10.84, longitude: 106.80);
        await SeedStopRouteAsync(stop.Id);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(Latitude: 10.85, Longitude: 106.81));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<StopResponse>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(10.85, body.Data.Latitude);
        Assert.Equal(106.81, body.Data.Longitude);

        await using var db = _postgres.CreateDbContext();
        Assert.False(await db.StopRoutes.AnyAsync(r => r.StopId == stop.Id));
    }

    [Fact]
    public async Task UpdateStop_SameCoordinates_KeepsRoute()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var stop = await SeedCustomStopAsync(isActive: true, latitude: 10.84, longitude: 106.80);
        await SeedStopRouteAsync(stop.Id);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{stop.Id}",
            new UpdateStopRequest(Latitude: 10.84, Longitude: 106.80));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var db = _postgres.CreateDbContext();
        Assert.True(await db.StopRoutes.AnyAsync(r => r.StopId == stop.Id));
    }

    [Fact]
    public async Task UpdateStop_CampusCoordinatesChanged_DeletesAllRoutes()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var campus = await SeedCustomStopAsync(isActive: true, latitude: 10.84, longitude: 106.80, isCampus: true);
        var pickupA = await SeedCustomStopAsync(isActive: true, latitude: 10.85, longitude: 106.83);
        var pickupB = await SeedCustomStopAsync(isActive: true, latitude: 10.88, longitude: 106.81);
        await SeedStopRouteAsync(pickupA.Id);
        await SeedStopRouteAsync(pickupB.Id);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{campus.Id}",
            new UpdateStopRequest(Latitude: 10.86, Longitude: 106.82));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        // Điểm cuối của mọi tuyến là trạm trường nên cả hai tuyến đã lưu đều lỗi thời.
        Assert.False(await db.StopRoutes.AnyAsync(r => r.StopId == pickupA.Id || r.StopId == pickupB.Id));
    }

    [Fact]
    public async Task UpdateStop_NonCampusCoordinatesChanged_DeletesOnlyThatRoute()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var pickupA = await SeedCustomStopAsync(isActive: true, latitude: 10.85, longitude: 106.83);
        var pickupB = await SeedCustomStopAsync(isActive: true, latitude: 10.88, longitude: 106.81);
        await SeedStopRouteAsync(pickupA.Id);
        await SeedStopRouteAsync(pickupB.Id);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{pickupA.Id}",
            new UpdateStopRequest(Latitude: 10.86, Longitude: 106.84));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        Assert.False(await db.StopRoutes.AnyAsync(r => r.StopId == pickupA.Id));
        Assert.True(await db.StopRoutes.AnyAsync(r => r.StopId == pickupB.Id));
    }

    [Fact]
    public async Task UpdateStop_CampusSameCoordinates_KeepsAllRoutes()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var campus = await SeedCustomStopAsync(isActive: true, latitude: 10.84, longitude: 106.80, isCampus: true);
        var pickup = await SeedCustomStopAsync(isActive: true, latitude: 10.85, longitude: 106.83);
        await SeedStopRouteAsync(pickup.Id);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, admin.Email);

        var response = await client.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{campus.Id}",
            new UpdateStopRequest(Latitude: 10.84, Longitude: 106.80));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = _postgres.CreateDbContext();
        Assert.True(await db.StopRoutes.AnyAsync(r => r.StopId == pickup.Id));
    }

    [Fact]
    public async Task GetTrips_AfterCampusMove_EstimatedArrivalIsNull()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var campus = await SeedCustomStopAsync(isActive: true, latitude: 10.84, longitude: 106.80, isCampus: true);
        var pickup = await SeedCustomStopAsync(isActive: true, latitude: 10.85, longitude: 106.83);
        await SeedStopRouteAsync(pickup.Id, durationSeconds: 900);
        var trip = await SeedTripAsync(admin.Id, pickup.Id, StopConfiguration.FptuHcmId, TripStatus.OPEN);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var adminClient = factory.CreateClient();
        await AuthenticateAsync(adminClient, admin.Email);
        using var studentClient = factory.CreateClient();
        await AuthenticateAsync(studentClient, student.Email);

        var before = await GetTripsAsync(studentClient);
        Assert.Equal(trip.DepartureTime.AddSeconds(900), before.Single(t => t.Id == trip.Id).EstimatedArrivalTime);

        var move = await adminClient.PatchAsJsonAsync(
            $"/api/v1/admin/stops/{campus.Id}",
            new UpdateStopRequest(Latitude: 10.86, Longitude: 106.82));
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);

        var after = await GetTripsAsync(studentClient);
        Assert.Null(after.Single(t => t.Id == trip.Id).EstimatedArrivalTime);
    }

    [Fact]
    public async Task GetStops_ReturnsCoordinates()
    {
        var student = await SeedUserAsync(UserRole.STUDENT);
        var stop = await SeedCustomStopAsync(isActive: true, latitude: 10.8412, longitude: 106.8098);
        await using var factory = new StopsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        await AuthenticateAsync(client, student.Email);

        var response = await client.GetAsync("/api/v1/stops");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<StopResponse>>>(JsonOptions);
        Assert.NotNull(body);
        var returned = body.Data.Single(s => s.Id == stop.Id);
        Assert.Equal(10.8412, returned.Latitude);
        Assert.Equal(106.8098, returned.Longitude);
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"stops.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@fbus.test",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Stop> SeedCustomStopAsync(
        bool isActive,
        double? latitude = null,
        double? longitude = null,
        bool isCampus = false)
    {
        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"TST_{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            Name = "Trạm kiểm thử",
            Address = "Địa chỉ kiểm thử",
            IsCampus = isCampus,
            IsActive = isActive,
            Latitude = latitude,
            Longitude = longitude,
        };

        await using var db = _postgres.CreateDbContext();
        db.Stops.Add(stop);
        await db.SaveChangesAsync();
        _createdStopIds.Add(stop.Id);
        return stop;
    }

    private async Task SeedStopRouteAsync(Guid stopId, int durationSeconds = 900)
    {
        await using var db = _postgres.CreateDbContext();
        db.StopRoutes.Add(new StopRoute
        {
            StopId = stopId,
            DistanceMeters = 5000,
            DurationSeconds = durationSeconds,
            Geometry = "[[106.80,10.84],[106.81,10.8412]]",
            Source = "MANUAL",
            ComputedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private async Task<Trip> SeedTripAsync(Guid createdBy, Guid origin, Guid destination, TripStatus status)
    {
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{Guid.NewGuid():N}"[..20],
            ServiceDate = new DateOnly(2030, 7, 1),
            SlotKey = "SLOT_1_MORNING",
            Direction = origin == StopConfiguration.FptuHcmId ? TripDirection.FROM_CAMPUS : TripDirection.TO_CAMPUS,
            OriginStopId = origin,
            DestinationStopId = destination,
            DepartureTime = new DateTimeOffset(2030, 7, 1, 6, 0, 0, TimeSpan.FromHours(7)).ToUniversalTime(),
            Capacity = 45,
            AvailableSeats = 45,
            Status = status,
            CreatedBy = createdBy,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        _createdTripIds.Add(trip.Id);
        return trip;
    }

    private async Task<Booking> SeedBookingAsync(Trip trip, Guid studentId, BookingStatus status)
    {
        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            TripId = trip.Id,
            StudentId = studentId,
            ServiceDate = trip.ServiceDate,
            SlotKey = trip.SlotKey,
            Direction = trip.Direction,
            Status = status,
            QueueSeq = status == BookingStatus.WAITLISTED ? 1 : null,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    private static async Task<IReadOnlyList<TripSummaryResponse>> GetTripsAsync(HttpClient client)
    {
        var res = await client.GetAsync("/api/v1/trips?date=2030-07-01");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(body);
        return body.Data;
    }

    private static async Task AuthenticateAsync(HttpClient client, string email)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(email));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(body);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.Data.AccessToken);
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

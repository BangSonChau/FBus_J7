using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Vehicles;

[Collection(PostgresCollection.Name)]
public sealed class AdminVehiclesIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;
    private readonly List<Guid> _createdTripIds = [];
    private readonly List<Guid> _createdVehicleIds = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = _postgres.CreateDbContext();
        if (_createdTripIds.Count > 0)
        {
            await db.Trips.Where(t => _createdTripIds.Contains(t.Id)).ExecuteDeleteAsync();
        }

        if (_createdVehicleIds.Count > 0)
        {
            await db.Vehicles.Where(v => _createdVehicleIds.Contains(v.Id)).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task VehiclesEndpoints_WithoutToken_Return401Unauthorized()
    {
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var getRes = await client.GetAsync("/api/v1/admin/vehicles");
        Assert.Equal(HttpStatusCode.Unauthorized, getRes.StatusCode);
        await AssertErrorEnvelopeAsync(getRes, ErrorCodes.Unauthorized);

        var postRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Bus Test",
                LicensePlate = $"51B-{Random.Shared.Next(100, 999)}.99",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.VinhomesId,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, postRes.StatusCode);
        await AssertErrorEnvelopeAsync(postRes, ErrorCodes.Unauthorized);

        var patchRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{Guid.NewGuid()}",
            new UpdateVehicleRequest { IsActive = false },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, patchRes.StatusCode);
        await AssertErrorEnvelopeAsync(patchRes, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task VehiclesEndpoints_NonAdminRole_Return403ForbiddenRole(UserRole role)
    {
        var user = await SeedUserAsync(role);
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var getRes = await client.GetAsync("/api/v1/admin/vehicles");
        Assert.Equal(HttpStatusCode.Forbidden, getRes.StatusCode);
        await AssertErrorEnvelopeAsync(getRes, ErrorCodes.ForbiddenRole);

        var postRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Bus Role Check",
                LicensePlate = $"51B-{Random.Shared.Next(100, 999)}.88",
                Color = "Cam",
                Capacity = 45,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, postRes.StatusCode);
        await AssertErrorEnvelopeAsync(postRes, ErrorCodes.ForbiddenRole);

        var patchRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{Guid.NewGuid()}",
            new UpdateVehicleRequest { IsActive = false },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, patchRes.StatusCode);
        await AssertErrorEnvelopeAsync(patchRes, ErrorCodes.ForbiddenRole);
    }

    [Fact]
    public async Task CreateVehicle_NormalizesPlate_CreatesStationAndBackup_RejectsDuplicateAndCampusStop()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var suffix = Random.Shared.Next(1000, 9999);
        var rawPlate = $" 51b-{suffix}.45 ";
        var normalizedPlate = $"51B-{suffix}.45";

        // 1. Tạo xe gắn trạm Vinhomes với biển số chữ thường + khoảng trắng thừa
        var stationRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "  F-Bus Test Station  ",
                LicensePlate = rawPlate,
                Color = " Cam ",
                Capacity = 45,
                AssignedStopId = StopConfiguration.VinhomesId,
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Created, stationRes.StatusCode);
        var stationBody = await stationRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions);
        Assert.NotNull(stationBody);
        var stationVehicle = stationBody.Data;
        _createdVehicleIds.Add(stationVehicle.Id);

        Assert.Equal("F-Bus Test Station", stationVehicle.Name);
        Assert.Equal(normalizedPlate, stationVehicle.LicensePlate);
        Assert.Equal("Cam", stationVehicle.Color);
        Assert.Equal(45, stationVehicle.Capacity);
        Assert.NotNull(stationVehicle.AssignedStop);
        Assert.Equal(StopConfiguration.VinhomesId, stationVehicle.AssignedStop.Id);
        Assert.False(stationVehicle.IsBackup);
        Assert.True(stationVehicle.IsActive);
        Assert.Equal(0, stationVehicle.ActiveTripCount);

        // 2. Tạo xe dự phòng (assignedStopId = null)
        var backupPlate = $"51B-{suffix + 1}.99";
        var backupRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Xe dự phòng test",
                LicensePlate = backupPlate,
                Color = "Bạc",
                Capacity = 29,
                AssignedStopId = null,
            },
            JsonOptions);

        Assert.Equal(HttpStatusCode.Created, backupRes.StatusCode);
        var backupBody = await backupRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions);
        Assert.NotNull(backupBody);
        _createdVehicleIds.Add(backupBody.Data.Id);
        Assert.Null(backupBody.Data.AssignedStop);
        Assert.True(backupBody.Data.IsBackup);

        // 3. Trùng biển số (kể cả viết thường) → 400 VALIDATION_ERROR
        var dupRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Trùng biển",
                LicensePlate = $"51b-{suffix}.45",
                Color = "Trắng",
                Capacity = 45,
                AssignedStopId = StopConfiguration.KtxDhqgId,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, dupRes.StatusCode);
        await AssertErrorEnvelopeAsync(dupRes, ErrorCodes.ValidationError);

        // 4. Gắn vào trạm Campus → 400 VALIDATION_ERROR
        var campusRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Xe gắn campus",
                LicensePlate = $"51B-{suffix + 2}.11",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.FptuHcmId,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, campusRes.StatusCode);
        await AssertErrorEnvelopeAsync(campusRes, ErrorCodes.ValidationError);

        // 5. Trạm không tồn tại → 404 RESOURCE_NOT_FOUND
        var missingStopRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Xe trạm lạ",
                LicensePlate = $"51B-{suffix + 3}.11",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = Guid.NewGuid(),
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, missingStopRes.StatusCode);
        await AssertErrorEnvelopeAsync(missingStopRes, ErrorCodes.ResourceNotFound);

        // 6. Capacity <= 0 hoặc thiếu trường → 400 VALIDATION_ERROR
        var badCapacityRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Xe 0 chỗ",
                LicensePlate = $"51B-{suffix + 4}.11",
                Color = "Cam",
                Capacity = 0,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badCapacityRes.StatusCode);
        await AssertErrorEnvelopeAsync(badCapacityRes, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task GetVehicles_FiltersByStopIncludeBackupOnlyActiveAndSlotAvailability()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var busVinhomesDraft = await SeedVehicleAsync(StopConfiguration.VinhomesId, isActive: true);
        var busVinhomesCancelled = await SeedVehicleAsync(StopConfiguration.VinhomesId, isActive: true);
        var busVinhomesInactive = await SeedVehicleAsync(StopConfiguration.VinhomesId, isActive: false);
        var busKtx = await SeedVehicleAsync(StopConfiguration.KtxDhqgId, isActive: true);
        var busBackup = await SeedVehicleAsync(null, isActive: true);

        var serviceDate = new DateOnly(2027, 8, 15);
        await SeedTripAsync(admin.Id, busVinhomesDraft.Id, serviceDate, "SLOT_1_MORNING", TripDirection.TO_CAMPUS, TripStatus.DRAFT);
        await SeedTripAsync(admin.Id, busVinhomesCancelled.Id, serviceDate, "SLOT_1_MORNING", TripDirection.TO_CAMPUS, TripStatus.CANCELLED);

        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        // 1. Chỉ trạm Vinhomes (includeBackup=false) -> có Draft, Cancelled, Inactive; không có KTX hay Backup
        var stopOnlyRes = await client.GetAsync($"/api/v1/admin/vehicles?stopId={StopConfiguration.VinhomesId}");
        Assert.Equal(HttpStatusCode.OK, stopOnlyRes.StatusCode);
        var stopOnly = (await stopOnlyRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<VehicleResponse>>>(JsonOptions))!.Data;

        Assert.Contains(stopOnly, v => v.Id == busVinhomesDraft.Id && v.ActiveTripCount == 1);
        Assert.Contains(stopOnly, v => v.Id == busVinhomesCancelled.Id && v.ActiveTripCount == 0);
        Assert.Contains(stopOnly, v => v.Id == busVinhomesInactive.Id);
        Assert.DoesNotContain(stopOnly, v => v.Id == busKtx.Id);
        Assert.DoesNotContain(stopOnly, v => v.Id == busBackup.Id);

        // 2. Vinhomes + includeBackup=true + onlyActive=true + TO_CAMPUS 2027-08-15 SLOT_1_MORNING
        //    -> Draft giữ busVinhomesDraft (ẩn); Cancelled nhả busVinhomesCancelled (hiện); busBackup hiện; Inactive ẩn
        var availableToRes = await client.GetAsync(
            $"/api/v1/admin/vehicles?stopId={StopConfiguration.VinhomesId}&includeBackup=true&onlyActive=true&serviceDate=2027-08-15&slotKey=SLOT_1_MORNING&direction=TO_CAMPUS");
        Assert.Equal(HttpStatusCode.OK, availableToRes.StatusCode);
        var availableTo = (await availableToRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<VehicleResponse>>>(JsonOptions))!.Data;

        Assert.DoesNotContain(availableTo, v => v.Id == busVinhomesDraft.Id);
        Assert.DoesNotContain(availableTo, v => v.Id == busVinhomesInactive.Id);
        Assert.DoesNotContain(availableTo, v => v.Id == busKtx.Id);
        Assert.Contains(availableTo, v => v.Id == busVinhomesCancelled.Id);
        Assert.Contains(availableTo, v => v.Id == busBackup.Id);

        // 3. Chiều ngược lại FROM_CAMPUS cùng ngày/slot -> busVinhomesDraft VẪN khả dụng
        var availableFromRes = await client.GetAsync(
            $"/api/v1/admin/vehicles?stopId={StopConfiguration.VinhomesId}&onlyActive=true&serviceDate=2027-08-15&slotKey=SLOT_1_MORNING&direction=FROM_CAMPUS");
        Assert.Equal(HttpStatusCode.OK, availableFromRes.StatusCode);
        var availableFrom = (await availableFromRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<VehicleResponse>>>(JsonOptions))!.Data;
        Assert.Contains(availableFrom, v => v.Id == busVinhomesDraft.Id);

        // 4. Truyền thiếu tham số lịch (chỉ có serviceDate) -> 400 VALIDATION_ERROR
        var partialScheduleRes = await client.GetAsync("/api/v1/admin/vehicles?serviceDate=2027-08-15");
        Assert.Equal(HttpStatusCode.BadRequest, partialScheduleRes.StatusCode);
        await AssertErrorEnvelopeAsync(partialScheduleRes, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task UpdateVehicle_AllowsToggleActive_GuardsStopChangeCapacityAndLockedPlateColor()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        // Xe 1: có 1 chuyến OPEN (40 chỗ, đã đặt 30 => available 10) và 1 chuyến DRAFT (35 chỗ)
        var busOpenAndDraft = await SeedVehicleAsync(StopConfiguration.VinhomesId, capacity: 45);
        await SeedTripAsync(admin.Id, busOpenAndDraft.Id, new DateOnly(2027, 8, 20), "SLOT_1_MORNING", TripDirection.TO_CAMPUS, TripStatus.OPEN, capacity: 40, availableSeats: 10);
        await SeedTripAsync(admin.Id, busOpenAndDraft.Id, new DateOnly(2027, 8, 20), "SLOT_1_MORNING", TripDirection.FROM_CAMPUS, TripStatus.DRAFT, capacity: 35, availableSeats: 35);

        // 1. Tắt xe -> luôn 200 kèm activeTripCount == 2, giữ nguyên AssignedStop
        var disableRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOpenAndDraft.Id}",
            new UpdateVehicleRequest { IsActive = false },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, disableRes.StatusCode);
        var disabled = (await disableRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.False(disabled.IsActive);
        Assert.Equal(2, disabled.ActiveTripCount);
        Assert.NotNull(disabled.AssignedStop);
        Assert.Equal(StopConfiguration.VinhomesId, disabled.AssignedStop.Id);

        // 2. Đổi trạm sang KTX hoặc chuyển về xe dự phòng (assignedStopId: null tường minh) khi còn chuyến -> 400
        var changeStopRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOpenAndDraft.Id}",
            new UpdateVehicleRequest { AssignedStopId = StopConfiguration.KtxDhqgId },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, changeStopRes.StatusCode);
        await AssertErrorEnvelopeAsync(changeStopRes, ErrorCodes.ValidationError);

        using var toBackupContent = new StringContent("""{"assignedStopId":null}""", Encoding.UTF8, "application/json");
        var toBackupWhileActiveRes = await client.PatchAsync($"/api/v1/admin/vehicles/{busOpenAndDraft.Id}", toBackupContent);
        Assert.Equal(HttpStatusCode.BadRequest, toBackupWhileActiveRes.StatusCode);
        await AssertErrorEnvelopeAsync(toBackupWhileActiveRes, ErrorCodes.ValidationError);

        // 3. Giảm capacity xuống 34 (< 35 của chuyến DRAFT) -> 400; giảm xuống 35 (>= 30 bookedSeats và >= 35 DRAFT) -> 200
        var tooSmallCapacityRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOpenAndDraft.Id}",
            new UpdateVehicleRequest { Capacity = 34 },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, tooSmallCapacityRes.StatusCode);
        await AssertErrorEnvelopeAsync(tooSmallCapacityRes, ErrorCodes.ValidationError);

        var okCapacityRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOpenAndDraft.Id}",
            new UpdateVehicleRequest { Capacity = 35 },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, okCapacityRes.StatusCode);

        // 4. Đổi màu/biển khi chỉ có DRAFT/OPEN (chưa LOCKED/BOARDING) -> 200 OK
        var updateColorWhileOpenRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOpenAndDraft.Id}",
            new UpdateVehicleRequest { Color = "Xanh lá" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, updateColorWhileOpenRes.StatusCode);

        // Xe 2: chỉ có 1 chuyến OPEN đã đặt 30/40 (không có DRAFT) -> giảm 29 -> 400, giảm 30 -> 200
        var busOnlyOpen = await SeedVehicleAsync(StopConfiguration.KtxDhqgId, capacity: 40);
        await SeedTripAsync(admin.Id, busOnlyOpen.Id, new DateOnly(2027, 8, 21), "SLOT_2_MORNING", TripDirection.TO_CAMPUS, TripStatus.OPEN, capacity: 40, availableSeats: 10);

        var belowBookedRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOnlyOpen.Id}",
            new UpdateVehicleRequest { Capacity = 29 },
            JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, belowBookedRes.StatusCode);

        var exactBookedRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busOnlyOpen.Id}",
            new UpdateVehicleRequest { Capacity = 30 },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, exactBookedRes.StatusCode);

        // Xe 3: đang gắn chuyến LOCKED -> sửa licensePlate hoặc color -> 409 INVALID_STATE_TRANSITION
        var busLocked = await SeedVehicleAsync(StopConfiguration.VinhomesId, capacity: 45);
        await SeedTripAsync(admin.Id, busLocked.Id, new DateOnly(2027, 8, 22), "SLOT_1_MORNING", TripDirection.TO_CAMPUS, TripStatus.LOCKED);

        var editPlateLockedRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busLocked.Id}",
            new UpdateVehicleRequest { LicensePlate = $"51B-{Random.Shared.Next(1000, 9999)}.77" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, editPlateLockedRes.StatusCode);
        await AssertErrorEnvelopeAsync(editPlateLockedRes, ErrorCodes.InvalidStateTransition);

        var editColorLockedRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busLocked.Id}",
            new UpdateVehicleRequest { Color = "Đen" },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, editColorLockedRes.StatusCode);
        await AssertErrorEnvelopeAsync(editColorLockedRes, ErrorCodes.InvalidStateTransition);

        // Xe 4: chỉ có chuyến COMPLETED/CANCELLED -> cho đổi trạm <-> dự phòng tự do (200)
        var busFinished = await SeedVehicleAsync(StopConfiguration.VinhomesId, capacity: 45);
        await SeedTripAsync(admin.Id, busFinished.Id, new DateOnly(2027, 8, 23), "SLOT_1_MORNING", TripDirection.TO_CAMPUS, TripStatus.COMPLETED);

        using var toBackupOk = new StringContent("""{"assignedStopId":null}""", Encoding.UTF8, "application/json");
        var backupOkRes = await client.PatchAsync($"/api/v1/admin/vehicles/{busFinished.Id}", toBackupOk);
        Assert.Equal(HttpStatusCode.OK, backupOkRes.StatusCode);
        var nowBackup = (await backupOkRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.True(nowBackup.IsBackup);
        Assert.Null(nowBackup.AssignedStop);

        var backToStationRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{busFinished.Id}",
            new UpdateVehicleRequest { AssignedStopId = StopConfiguration.DhGtvtId },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, backToStationRes.StatusCode);
        var nowStation = (await backToStationRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.False(nowStation.IsBackup);
        Assert.Equal(StopConfiguration.DhGtvtId, nowStation.AssignedStop?.Id);
    }

    [Fact]
    public async Task CreateVehicle_WithFuelAndSpeed_PersistsRoundedValues_AndWithoutThemReturnsNulls()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var withValuesRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Bus Fuel",
                LicensePlate = $"51B-{Random.Shared.Next(1000, 9999)}.11",
                Color = "Cam",
                Capacity = 45,
                AssignedStopId = StopConfiguration.VinhomesId,
                FuelConsumptionLitersPer100Km = 22.456m,
                AverageSpeedKmh = 30m,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, withValuesRes.StatusCode);
        var withValues = (await withValuesRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        _createdVehicleIds.Add(withValues.Id);
        Assert.Equal(22.46m, withValues.FuelConsumptionLitersPer100Km);
        Assert.Equal(30m, withValues.AverageSpeedKmh);

        await using (var db = _postgres.CreateDbContext())
        {
            var saved = await db.Vehicles.AsNoTracking().SingleAsync(v => v.Id == withValues.Id);
            Assert.Equal(22.46m, saved.FuelConsumptionLitersPer100Km);
            Assert.Equal(30m, saved.AverageSpeedKmh);
        }

        var withoutRes = await client.PostAsJsonAsync(
            "/api/v1/admin/vehicles",
            new CreateVehicleRequest
            {
                Name = "Bus Legacy",
                LicensePlate = $"51B-{Random.Shared.Next(1000, 9999)}.22",
                Color = "Cam",
                Capacity = 45,
            },
            JsonOptions);
        Assert.Equal(HttpStatusCode.Created, withoutRes.StatusCode);
        var without = (await withoutRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        _createdVehicleIds.Add(without.Id);
        Assert.Null(without.FuelConsumptionLitersPer100Km);
        Assert.Null(without.AverageSpeedKmh);
    }

    [Theory]
    [InlineData("fuelConsumptionLitersPer100Km", 0)]
    [InlineData("fuelConsumptionLitersPer100Km", -5)]
    [InlineData("fuelConsumptionLitersPer100Km", 100.01)]
    [InlineData("fuelConsumptionLitersPer100Km", 0.004)]
    [InlineData("averageSpeedKmh", 0)]
    [InlineData("averageSpeedKmh", -1)]
    [InlineData("averageSpeedKmh", 150.01)]
    public async Task CreateAndUpdateVehicle_FuelOrSpeedOutOfRange_Returns400(string field, double value)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var existing = await SeedVehicleAsync(StopConfiguration.VinhomesId);
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var number = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var plate = $"51B-{Random.Shared.Next(1000, 9999)}.33";
        using var createBody = new StringContent(
            $$"""{"name":"Bus Bad","licensePlate":"{{plate}}","color":"Cam","capacity":45,"{{field}}":{{number}}}""",
            Encoding.UTF8,
            "application/json");
        var createRes = await client.PostAsync("/api/v1/admin/vehicles", createBody);
        Assert.Equal(HttpStatusCode.BadRequest, createRes.StatusCode);
        await AssertErrorEnvelopeAsync(createRes, ErrorCodes.ValidationError);

        await using (var db = _postgres.CreateDbContext())
        {
            Assert.False(await db.Vehicles.AnyAsync(v => v.LicensePlate == plate));
        }

        using var patchBody = new StringContent($$"""{"{{field}}":{{number}}}""", Encoding.UTF8, "application/json");
        var patchRes = await client.PatchAsync($"/api/v1/admin/vehicles/{existing.Id}", patchBody);
        Assert.Equal(HttpStatusCode.BadRequest, patchRes.StatusCode);
        await AssertErrorEnvelopeAsync(patchRes, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task UpdateVehicle_FuelAndSpeed_SetKeepClearAndAllowedWhileOnActiveTrip()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var vehicle = await SeedVehicleAsync(StopConfiguration.VinhomesId);
        await SeedTripAsync(admin.Id, vehicle.Id, new DateOnly(2027, 9, 21), "SLOT_1_MORNING", TripDirection.TO_CAMPUS, TripStatus.LOCKED, capacity: 45, availableSeats: 20);
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        // Seed không có thông số (xe cũ) -> GET trả null
        var listRes = await client.GetAsync("/api/v1/admin/vehicles?onlyActive=true&stopId=" + StopConfiguration.VinhomesId);
        var listed = (await listRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<VehicleResponse>>>(JsonOptions))!.Data
            .Single(v => v.Id == vehicle.Id);
        Assert.Null(listed.FuelConsumptionLitersPer100Km);
        Assert.Null(listed.AverageSpeedKmh);

        // Đặt cả hai khi xe đang gắn chuyến LOCKED -> vẫn 200
        var setRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{vehicle.Id}",
            new UpdateVehicleRequest { FuelConsumptionLitersPer100Km = 18m, AverageSpeedKmh = 28.5m },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, setRes.StatusCode);
        var set = (await setRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.Equal(18m, set.FuelConsumptionLitersPer100Km);
        Assert.Equal(28.5m, set.AverageSpeedKmh);

        // Không gửi trường -> giữ nguyên
        var keepRes = await client.PatchAsJsonAsync(
            $"/api/v1/admin/vehicles/{vehicle.Id}",
            new UpdateVehicleRequest { IsActive = true },
            JsonOptions);
        Assert.Equal(HttpStatusCode.OK, keepRes.StatusCode);
        var kept = (await keepRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.Equal(18m, kept.FuelConsumptionLitersPer100Km);
        Assert.Equal(28.5m, kept.AverageSpeedKmh);

        // Gửi null tường minh một trường -> chỉ trường đó bị xóa
        using var clearFuel = new StringContent("""{"fuelConsumptionLitersPer100Km":null}""", Encoding.UTF8, "application/json");
        var clearFuelRes = await client.PatchAsync($"/api/v1/admin/vehicles/{vehicle.Id}", clearFuel);
        Assert.Equal(HttpStatusCode.OK, clearFuelRes.StatusCode);
        var afterClearFuel = (await clearFuelRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.Null(afterClearFuel.FuelConsumptionLitersPer100Km);
        Assert.Equal(28.5m, afterClearFuel.AverageSpeedKmh);

        using var clearSpeed = new StringContent("""{"averageSpeedKmh":null}""", Encoding.UTF8, "application/json");
        var clearSpeedRes = await client.PatchAsync($"/api/v1/admin/vehicles/{vehicle.Id}", clearSpeed);
        Assert.Equal(HttpStatusCode.OK, clearSpeedRes.StatusCode);
        var afterClearSpeed = (await clearSpeedRes.Content.ReadFromJsonAsync<ApiResponse<VehicleResponse>>(JsonOptions))!.Data;
        Assert.Null(afterClearSpeed.AverageSpeedKmh);

        await using var db = _postgres.CreateDbContext();
        var saved = await db.Vehicles.AsNoTracking().SingleAsync(v => v.Id == vehicle.Id);
        Assert.Null(saved.FuelConsumptionLitersPer100Km);
        Assert.Null(saved.AverageSpeedKmh);
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"vehicles.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Vehicle> SeedVehicleAsync(Guid? assignedStopId, bool isActive = true, int capacity = 45)
    {
        var plate = $"51T-{Random.Shared.Next(10000, 99999)}";
        var vehicle = new Vehicle
        {
            Id = Guid.NewGuid(),
            Name = $"Bus {plate}",
            LicensePlate = plate,
            Color = "Cam",
            Capacity = capacity,
            AssignedStopId = assignedStopId,
            IsActive = isActive,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();
        _createdVehicleIds.Add(vehicle.Id);
        return vehicle;
    }

    private async Task<Trip> SeedTripAsync(
        Guid creatorId,
        Guid vehicleId,
        DateOnly serviceDate,
        string slotKey,
        TripDirection direction,
        TripStatus status,
        int capacity = 45,
        int availableSeats = 45)
    {
        var clock = direction == TripDirection.TO_CAMPUS ? new TimeOnly(6, 15) : new TimeOnly(9, 45);
        var departureLocal = new DateTimeOffset(serviceDate.ToDateTime(clock), VietnamOffset);
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-{serviceDate:yyyyMMdd}-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            ServiceDate = serviceDate,
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.VinhomesId : StopConfiguration.FptuHcmId,
            DestinationStopId = direction == TripDirection.TO_CAMPUS ? StopConfiguration.FptuHcmId : StopConfiguration.VinhomesId,
            DepartureTime = departureLocal.ToUniversalTime(),
            Capacity = capacity,
            AvailableSeats = availableSeats,
            NextQueueSeq = 1,
            VehicleId = vehicleId,
            Status = status,
            CreatedBy = creatorId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        _createdTripIds.Add(trip.Id);
        return trip;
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

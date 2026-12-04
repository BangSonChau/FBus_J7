using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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

/// <summary>
/// BR-29. Giá xăng mặc định 22.000 đồng/lít; tuyến 10 km nên chi phí một chuyến = 10 × (lít/100 km ÷ 100) × 22.000.
/// Mỗi test dùng ngày dịch vụ riêng và dọn mọi dữ liệu đã tạo vì danh sách xe ứng viên dùng chung toàn DB.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class VehicleSuggestionsIntegrationTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly DateTimeOffset Now = new(2040, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;
    private readonly List<Guid> _userIds = [];
    private readonly List<Guid> _tripIds = [];
    private readonly List<Guid> _vehicleIds = [];
    private readonly List<Guid> _stopIds = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = _postgres.CreateDbContext();
        await db.Bookings.Where(b => _tripIds.Contains(b.TripId)).ExecuteDeleteAsync();
        await db.Trips.Where(t => _tripIds.Contains(t.Id)).ExecuteDeleteAsync();
        await db.Vehicles.Where(v => _vehicleIds.Contains(v.Id)).ExecuteDeleteAsync();
        await db.StopRoutes.Where(r => _stopIds.Contains(r.StopId)).ExecuteDeleteAsync();
        await db.Stops.Where(s => _stopIds.Contains(s.Id)).ExecuteDeleteAsync();
        await db.Users
            .Where(u => _userIds.Contains(u.Id) && !db.Trips.Any(t => t.CreatedBy == u.Id))
            .ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Suggestions_WithoutToken_Returns401()
    {
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var res = await client.GetAsync("/api/v1/admin/vehicle-suggestions?serviceDate=2040-03-01");

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        await AssertErrorAsync(res, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    public async Task Suggestions_NonAdmin_Returns403(UserRole role)
    {
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, await SeedUserAsync(role));

        var res = await client.GetAsync("/api/v1/admin/vehicle-suggestions?serviceDate=2040-03-01");

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        await AssertErrorAsync(res, ErrorCodes.ForbiddenRole);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?serviceDate=")]
    [InlineData("?serviceDate=khong-phai-ngay")]
    [InlineData("?serviceDate=2040-13-45")]
    public async Task Suggestions_MissingOrInvalidDate_Returns400(string query)
    {
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        using var client = await LoginAsync(factory, await SeedUserAsync(UserRole.ADMIN));

        var res = await client.GetAsync("/api/v1/admin/vehicle-suggestions" + query);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        await AssertErrorAsync(res, ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task FuelSaving_PicksCheapestSmallerVehicleThatKeepsHeadroom()
    {
        var date = new DateOnly(2040, 3, 1);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 30m); // 66.000 đồng
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 7);
        var tiny = await SeedVehicleAsync(8, 5m); // rẻ nhất nhưng < 9 ghế cần (7 vé + chừa chỗ)
        var medium = await SeedVehicleAsync(25, 20m); // 44.000 đồng
        var small = await SeedVehicleAsync(16, 12m); // 26.400 đồng

        var items = await GetSuggestionsAsync(date);

        var item = Assert.Single(items, i => i.TripId == trip.Id);
        Assert.Equal(VehicleSuggestionKind.FUEL_SAVING, item.Kind);
        Assert.Equal(small.Id, item.SuggestedVehicle.Id);
        Assert.Equal(16, item.SuggestedVehicle.Capacity);
        Assert.Equal(current.Id, item.CurrentVehicle?.Id);
        Assert.Equal(39_600, item.EstimatedSavingVnd);
        Assert.False(string.IsNullOrWhiteSpace(item.Reason));
        Assert.DoesNotContain(items, i => i.SuggestedVehicle.Id == tiny.Id || i.SuggestedVehicle.Id == medium.Id);
    }

    [Fact]
    public async Task FuelSaving_SavingBelowThreshold_ReturnsNoSuggestion()
    {
        var date = new DateOnly(2040, 3, 2);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 14m); // 30.800
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 7);
        await SeedVehicleAsync(20, 13.5m); // 29.700, tiết kiệm ~3,6% < 10%

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);
    }

    [Fact]
    public async Task FuelSaving_LockedTripNeedsNoHeadroom_OpenTripDoes()
    {
        var date = new DateOnly(2040, 3, 3);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 30m);
        var otherCurrent = await SeedVehicleAsync(45, 30m);
        // 15 vé: xe 16 chỗ đủ cho chuyến LOCKED (cần 15) nhưng không đủ cho chuyến OPEN (cần max(17, 18) = 18).
        var open = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 15, slotKey: "SLOT_1_MORNING");
        var locked = await SeedTripAsync(date, stop, TripStatus.LOCKED, otherCurrent, capacity: 45, booked: 15, slotKey: "SLOT_2_MORNING");
        var small = await SeedVehicleAsync(16, 12m);

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == open.Id);
        var item = Assert.Single(items, i => i.TripId == locked.Id);
        Assert.Equal(small.Id, item.SuggestedVehicle.Id);
    }

    [Fact]
    public async Task NeverSuggestsVehicleSmallerThanBookedSeats()
    {
        var date = new DateOnly(2040, 3, 4);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 30m);
        var trip = await SeedTripAsync(date, stop, TripStatus.LOCKED, current, capacity: 45, booked: 12);
        await SeedVehicleAsync(10, 5m);

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);
    }

    [Fact]
    public async Task WaitlistRescue_PicksVehicleThatSeatsMostWaitlistedPeople()
    {
        var date = new DateOnly(2040, 3, 5);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(16, 12m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 16, booked: 16, waitlisted: 3);
        var big = await SeedVehicleAsync(45, 30m); // đắt xăng hơn nhưng cứu đủ 3 người
        await SeedVehicleAsync(18, 10m); // chỉ cứu được 2 người

        var items = await GetSuggestionsAsync(date);

        var item = Assert.Single(items, i => i.TripId == trip.Id);
        Assert.Equal(VehicleSuggestionKind.WAITLIST_RESCUE, item.Kind);
        Assert.Equal(big.Id, item.SuggestedVehicle.Id);
        Assert.Null(item.EstimatedSavingVnd);
    }

    [Fact]
    public async Task WaitlistRescue_AtOrAfterLockTime_ReturnsNoRescue()
    {
        var date = new DateOnly(2040, 3, 6);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(16, 12m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 16, booked: 16, waitlisted: 3);
        await SeedVehicleAsync(45, 30m);

        // Chuyến 06:00 ngày 06/03 (giờ VN) ⇒ mốc T-12h là 18:00 ngày 05/03 (giờ VN).
        var items = await GetSuggestionsAsync(date, trip.DepartureTime - TimeSpan.FromHours(12));

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);
    }

    [Fact]
    public async Task MissingRoute_ReturnsNoSuggestion()
    {
        var date = new DateOnly(2040, 3, 7);
        var stop = await SeedStopWithRouteAsync(routeDistanceMeters: null);
        var current = await SeedVehicleAsync(45, 30m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 7);
        await SeedVehicleAsync(16, 12m);

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);
    }

    [Fact]
    public async Task MissingFuelOrSpeedData_VehicleIsSkipped()
    {
        var date = new DateOnly(2040, 3, 8);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 30m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 7);
        await SeedVehicleAsync(16, fuel: null, speed: 30m); // thiếu mức tiêu hao
        await SeedVehicleAsync(16, fuel: 12m, speed: null); // thiếu vận tốc

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);

        // Xe hiện tại thiếu thông số ⇒ không có cơ sở so sánh chi phí nên cũng không gợi ý.
        var date2 = new DateOnly(2040, 3, 9);
        var legacyCurrent = await SeedVehicleAsync(45, fuel: null, speed: null);
        var trip2 = await SeedTripAsync(date2, stop, TripStatus.OPEN, legacyCurrent, capacity: 45, booked: 7);
        await SeedVehicleAsync(16, 12m);

        var items2 = await GetSuggestionsAsync(date2);

        Assert.DoesNotContain(items2, i => i.TripId == trip2.Id);
    }

    [Fact]
    public async Task Candidate_InactiveOrAssignedToOtherStop_IsNotSuggested()
    {
        var date = new DateOnly(2040, 3, 10);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 30m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 7);
        await SeedVehicleAsync(16, 12m, isActive: false);
        await SeedVehicleAsync(16, 12m, assignedStopId: StopConfiguration.KtxDhqgId);

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);

        // Xe thuộc đúng trạm của chuyến thì được gợi ý.
        var ownStop = await SeedVehicleAsync(16, 12m, assignedStopId: stop);
        var items2 = await GetSuggestionsAsync(date);
        Assert.Equal(ownStop.Id, Assert.Single(items2, i => i.TripId == trip.Id).SuggestedVehicle.Id);
    }

    [Fact]
    public async Task VehicleOnAnotherTripInSameSlot_IsNotACandidate()
    {
        var date = new DateOnly(2040, 3, 11);
        var stopA = await SeedStopWithRouteAsync(10_000);
        var stopB = await SeedStopWithRouteAsync(10_000);
        var bigA = await SeedVehicleAsync(45, 30m);
        var smallB = await SeedVehicleAsync(16, 12m); // rẻ, nhưng đang chạy chuyến B cùng ca và chiều
        var tripA = await SeedTripAsync(date, stopA, TripStatus.OPEN, bigA, capacity: 45, booked: 7);
        await SeedTripAsync(date, stopB, TripStatus.OPEN, smallB, capacity: 16, booked: 7);

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == tripA.Id);
    }

    [Fact]
    public async Task TwoTripsSameSlot_NeverShareOneVehicle()
    {
        var date = new DateOnly(2040, 3, 12);
        var stopA = await SeedStopWithRouteAsync(20_000); // tuyến dài ⇒ tiết kiệm nhiều hơn
        var stopB = await SeedStopWithRouteAsync(10_000);
        var bigA = await SeedVehicleAsync(45, 30m);
        var bigB = await SeedVehicleAsync(45, 30m);
        var tripA = await SeedTripAsync(date, stopA, TripStatus.OPEN, bigA, capacity: 45, booked: 7);
        var tripB = await SeedTripAsync(date, stopB, TripStatus.OPEN, bigB, capacity: 45, booked: 7);
        var onlyFree = await SeedVehicleAsync(16, 12m);

        var one = await GetSuggestionsAsync(date);

        // Chỉ một xe rảnh: chuyến có lợi nhất (A, tuyến dài) nhận, chuyến còn lại giữ xe cũ.
        var single = Assert.Single(one);
        Assert.Equal(tripA.Id, single.TripId);
        Assert.Equal(onlyFree.Id, single.SuggestedVehicle.Id);

        var secondFree = await SeedVehicleAsync(16, 12m);
        var two = await GetSuggestionsAsync(date);

        Assert.Equal(2, two.Count);
        Assert.Equal(2, two.Select(i => i.SuggestedVehicle.Id).Distinct().Count());
        Assert.Contains(two, i => i.TripId == tripA.Id);
        Assert.Contains(two, i => i.TripId == tripB.Id);
        Assert.All(two, i => Assert.True(i.SuggestedVehicle.Id == onlyFree.Id || i.SuggestedVehicle.Id == secondFree.Id));
    }

    [Fact]
    public async Task KeepCurrent_WhenNothingIsBetter()
    {
        var date = new DateOnly(2040, 3, 13);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(16, 10m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 16, booked: 7);
        await SeedVehicleAsync(45, 30m);
        await SeedVehicleAsync(16, 12m);

        var items = await GetSuggestionsAsync(date);

        Assert.DoesNotContain(items, i => i.TripId == trip.Id);
    }

    [Fact]
    public async Task Suggestions_AreReadOnly_AndIgnoreCancelledDraftAndOtherDates()
    {
        var date = new DateOnly(2040, 3, 14);
        var stop = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(45, 30m);
        var cancelledVehicle = await SeedVehicleAsync(45, 30m);
        var draftVehicle = await SeedVehicleAsync(45, 30m);
        var trip = await SeedTripAsync(date, stop, TripStatus.OPEN, current, capacity: 45, booked: 7, slotKey: "SLOT_1_MORNING");
        await SeedTripAsync(date, stop, TripStatus.CANCELLED, cancelledVehicle, capacity: 45, booked: 0, slotKey: "SLOT_2_MORNING");
        await SeedTripAsync(date, stop, TripStatus.DRAFT, draftVehicle, capacity: 45, booked: 0, slotKey: "SLOT_3_AFTERNOON");
        await SeedTripAsync(date.AddDays(1), stop, TripStatus.OPEN, await SeedVehicleAsync(45, 30m), capacity: 45, booked: 7);
        await SeedVehicleAsync(16, 12m);

        var items = await GetSuggestionsAsync(date);

        Assert.Equal(trip.Id, Assert.Single(items).TripId);

        await using var db = _postgres.CreateDbContext();
        var saved = await db.Trips.AsNoTracking().SingleAsync(t => t.Id == trip.Id);
        Assert.Equal(current.Id, saved.VehicleId);
        Assert.Equal(38, saved.AvailableSeats);
    }

    [Fact]
    public async Task WaitlistRescue_Comparison_ShowsRescuedCountCostIncreaseAndReason()
    {
        var date = new DateOnly(2040, 2, 12);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var larger = await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 30m);
        var trip = await SeedTripAsync(date, stopId, TripStatus.OPEN, current, capacity: 16, booked: 16, waitlisted: 5);

        var items = await GetSuggestionsAsync(date);

        var item = Assert.Single(items);
        Assert.Equal(trip.Id, item.TripId);
        Assert.Equal(VehicleSuggestionKind.WAITLIST_RESCUE, item.Kind);
        Assert.NotNull(item.Comparison);
        var comparison = item.Comparison!;
        Assert.Equal(larger.Id, comparison.After.Vehicle.Id);

        Assert.Equal(16, comparison.Before.ConfirmedCount);
        Assert.Equal(5, comparison.Before.WaitlistedCount);
        Assert.Equal(16, comparison.Before.ServedCount);
        Assert.Equal(5, comparison.Before.UnservedCount);
        Assert.Equal(22_000L, comparison.Before.FuelCostVnd);

        Assert.Equal(21, comparison.After.ConfirmedCount);
        Assert.Equal(0, comparison.After.WaitlistedCount);
        Assert.Equal(21, comparison.After.ServedCount);
        Assert.Equal(0, comparison.After.UnservedCount);
        Assert.Equal(33_000L, comparison.After.FuelCostVnd);

        Assert.Equal(5, comparison.Delta.ServedCount);
        Assert.Equal(11_000L, comparison.Delta.FuelCostVnd);
        Assert.True(comparison.Delta.FuelCostVnd > 0);
        Assert.Equal(0, comparison.Delta.EtaMinutes);
        Assert.Contains("tốn thêm ~11.000 đ", item.Reason); // định dạng vi-VN, không phụ thuộc culture máy chủ
        Assert.Contains("để phục vụ thêm 5 sinh viên", item.Reason);
    }

    [Fact]
    public async Task FuelSaving_Comparison_DeltaZeroServedAndNegativeDeltaEqualsMinusSaving()
    {
        var date = new DateOnly(2040, 2, 13);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(capacity: 45, fuel: 22m, speed: 30m);
        var smaller = await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 30m);
        var trip = await SeedTripAsync(date, stopId, TripStatus.OPEN, current, capacity: 45, booked: 10);

        var items = await GetSuggestionsAsync(date);

        var item = Assert.Single(items);
        Assert.Equal(trip.Id, item.TripId);
        Assert.Equal(VehicleSuggestionKind.FUEL_SAVING, item.Kind);
        Assert.NotNull(item.Comparison);
        var comparison = item.Comparison!;
        Assert.Equal(smaller.Id, comparison.After.Vehicle.Id);
        Assert.Equal(0, comparison.Delta.ServedCount);
        Assert.True(comparison.Delta.FuelCostVnd < 0);
        Assert.Equal(-item.EstimatedSavingVnd, comparison.Delta.FuelCostVnd);
    }

    [Fact]
    public async Task Comparison_FuelCostAndEta_MatchFormulasWithAndWithoutSpeed()
    {
        var date = new DateOnly(2040, 2, 14);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: null);
        var larger = await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 40m);
        var trip = await SeedTripAsync(date, stopId, TripStatus.OPEN, current, capacity: 16, booked: 16, waitlisted: 5);

        var items = await GetSuggestionsAsync(date);

        var item = Assert.Single(items);
        Assert.Equal(trip.Id, item.TripId);
        Assert.NotNull(item.Comparison);
        var comparison = item.Comparison!;
        Assert.Equal(larger.Id, comparison.After.Vehicle.Id);

        Assert.Equal(22_000L, comparison.Before.FuelCostVnd);
        Assert.Equal(33_000L, comparison.After.FuelCostVnd);
        Assert.Equal(11_000L, comparison.Delta.FuelCostVnd);

        var expectedBeforeEta = trip.DepartureTime.AddSeconds(1200);
        var expectedAfterEta = trip.DepartureTime.AddMinutes(15);
        Assert.Equal(expectedBeforeEta, comparison.Before.EstimatedArrivalTime);
        Assert.Equal(expectedAfterEta, comparison.After.EstimatedArrivalTime);
        Assert.Equal(-5, comparison.Delta.EtaMinutes);
    }

    [Fact]
    public async Task Comparison_MultiTripInvariant_NeverReducesServedCount()
    {
        var date = new DateOnly(2040, 2, 15);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var smallCurrent = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var bigCurrent = await SeedVehicleAsync(capacity: 45, fuel: 22m, speed: 30m);
        await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 30m);
        await SeedVehicleAsync(capacity: 20, fuel: 12m, speed: 30m);

        await SeedTripAsync(date, stopId, TripStatus.OPEN, smallCurrent, capacity: 16, booked: 16, waitlisted: 4, slotKey: "SLOT_1_MORNING");
        await SeedTripAsync(date, stopId, TripStatus.OPEN, bigCurrent, capacity: 45, booked: 10, waitlisted: 0, slotKey: "SLOT_2_NOON");

        var items = await GetSuggestionsAsync(date);

        Assert.Equal(2, items.Count);
        Assert.All(items, item =>
        {
            Assert.NotNull(item.Comparison);
            var comparison = item.Comparison!;
            Assert.True(comparison.After.ServedCount >= comparison.Before.ServedCount);
        });
    }

    [Fact]
    public async Task NoSolution_WhenNoLargerVehicleAvailable_ReturnsNoSolutionWithShortageReason()
    {
        var date = new DateOnly(2040, 2, 16);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var current = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        await SeedVehicleAsync(capacity: 16, fuel: 9m, speed: 30m);
        var trip = await SeedTripAsync(date, stopId, TripStatus.OPEN, current, capacity: 16, booked: 16, waitlisted: 4);

        var items = await GetSuggestionsAsync(date);

        var item = Assert.Single(items, i => i.TripId == trip.Id);
        Assert.Equal(VehicleSuggestionKind.NO_SOLUTION, item.Kind);
        Assert.Null(item.SuggestedVehicle);
        Assert.Null(item.EstimatedSavingVnd);
        Assert.NotNull(item.Comparison);
        Assert.Null(item.Comparison!.After);
        Assert.Null(item.Comparison.Delta);
        Assert.Equal(16, item.Comparison.Before.ServedCount);
        Assert.Equal(4, item.Comparison.Before.UnservedCount);
        Assert.Contains("thiếu 4 ghế", item.Reason);
    }

    [Fact]
    public async Task VehicleContention_TwoRescueTripsOneLargeVehicle_AssignsOneAndMarksOtherNoSolution()
    {
        var date = new DateOnly(2040, 2, 17);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var currentA = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var currentB = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var sharedLarge = await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 30m);

        var tripMoreWaitlist = await SeedTripAsync(date, stopId, TripStatus.OPEN, currentA, capacity: 16, booked: 16, waitlisted: 5, slotKey: "SLOT_1_MORNING");
        var tripLessWaitlist = await SeedTripAsync(date, stopId, TripStatus.OPEN, currentB, capacity: 16, booked: 16, waitlisted: 2, slotKey: "SLOT_1_MORNING");

        var items = await GetSuggestionsAsync(date);

        Assert.Equal(2, items.Count);
        var winner = Assert.Single(items, i => i.TripId == tripMoreWaitlist.Id);
        var loser = Assert.Single(items, i => i.TripId == tripLessWaitlist.Id);

        Assert.Equal(VehicleSuggestionKind.WAITLIST_RESCUE, winner.Kind);
        Assert.Equal(sharedLarge.Id, winner.SuggestedVehicle?.Id);
        Assert.Equal(VehicleSuggestionKind.NO_SOLUTION, loser.Kind);
        Assert.Null(loser.SuggestedVehicle);

        var suggestedIds = items.Where(i => i.SuggestedVehicle is not null).Select(i => i.SuggestedVehicle!.Id).ToList();
        Assert.Equal(suggestedIds.Count, suggestedIds.Distinct().Count());
    }

    [Fact]
    public async Task DifferentSlots_SameVehicleCanBeSuggestedForBoth()
    {
        var date = new DateOnly(2040, 2, 18);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var currentA = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var currentB = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var large = await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 30m);

        var morningTrip = await SeedTripAsync(date, stopId, TripStatus.OPEN, currentA, capacity: 16, booked: 16, waitlisted: 3, slotKey: "SLOT_1_MORNING");
        var noonTrip = await SeedTripAsync(date, stopId, TripStatus.OPEN, currentB, capacity: 16, booked: 16, waitlisted: 3, slotKey: "SLOT_2_NOON");

        var items = await GetSuggestionsAsync(date);

        Assert.Equal(2, items.Count);
        var morningSuggestion = Assert.Single(items, i => i.TripId == morningTrip.Id);
        var noonSuggestion = Assert.Single(items, i => i.TripId == noonTrip.Id);
        Assert.Equal(VehicleSuggestionKind.WAITLIST_RESCUE, morningSuggestion.Kind);
        Assert.Equal(VehicleSuggestionKind.WAITLIST_RESCUE, noonSuggestion.Kind);
        Assert.Equal(large.Id, morningSuggestion.SuggestedVehicle?.Id);
        Assert.Equal(large.Id, noonSuggestion.SuggestedVehicle?.Id);
    }

    [Fact]
    public async Task EtaWarning_EmitsMessageAboveThresholdAndNullAtOrBelowThreshold()
    {
        var dateAtThreshold = new DateOnly(2040, 2, 19);
        var dateAboveThreshold = new DateOnly(2040, 2, 20);
        var stopId = await SeedStopWithRouteAsync(10_000); // DurationSeconds = 1200 (20 phút)

        // Ngưỡng mặc định 10 phút: 10 km / 20 km/h = 30 phút (lệch 10 phút <= 10 => null)
        var current1 = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        await SeedVehicleAsync(capacity: 29, fuel: 15m, speed: 20m);
        var tripAt = await SeedTripAsync(dateAtThreshold, stopId, TripStatus.OPEN, current1, capacity: 16, booked: 16, waitlisted: 3);

        var itemsAt = await GetSuggestionsAsync(dateAtThreshold);
        var itemAt = Assert.Single(itemsAt, i => i.TripId == tripAt.Id);
        Assert.Null(itemAt.Comparison.EtaWarning);

        // 10 km / 15 km/h = 40 phút (lệch 20 phút > 10 => có cảnh báo)
        var current2 = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        await SeedVehicleAsync(capacity: 35, fuel: 16m, speed: 15m);
        var tripAbove = await SeedTripAsync(dateAboveThreshold, stopId, TripStatus.OPEN, current2, capacity: 16, booked: 16, waitlisted: 16);

        var itemsAbove = await GetSuggestionsAsync(dateAboveThreshold);
        var itemAbove = Assert.Single(itemsAbove, i => i.TripId == tripAbove.Id);
        Assert.False(string.IsNullOrWhiteSpace(itemAbove.Comparison.EtaWarning));
    }

    [Fact]
    public async Task AfterLockTimeOrNoWaitlist_NeverReturnsNoSolution()
    {
        var date = new DateOnly(2040, 2, 21);
        var stopId = await SeedStopWithRouteAsync(10_000);
        var current1 = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var current2 = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);
        var current3 = await SeedVehicleAsync(capacity: 16, fuel: 10m, speed: 30m);

        var openAtLock = await SeedTripAsync(date, stopId, TripStatus.OPEN, current1, capacity: 16, booked: 16, waitlisted: 3, slotKey: "SLOT_1_MORNING");
        var lockedTrip = await SeedTripAsync(date, stopId, TripStatus.LOCKED, current2, capacity: 16, booked: 16, waitlisted: 3, slotKey: "SLOT_2_NOON");
        var noWaitlist = await SeedTripAsync(date, stopId, TripStatus.OPEN, current3, capacity: 16, booked: 16, waitlisted: 0, slotKey: "SLOT_3_AFTERNOON");

        var items = await GetSuggestionsAsync(date, openAtLock.DepartureTime - TimeSpan.FromHours(12));

        Assert.DoesNotContain(items, i => i.TripId == openAtLock.Id && i.Kind == VehicleSuggestionKind.NO_SOLUTION);
        Assert.DoesNotContain(items, i => i.TripId == lockedTrip.Id && i.Kind == VehicleSuggestionKind.NO_SOLUTION);
        Assert.DoesNotContain(items, i => i.TripId == noWaitlist.Id && i.Kind == VehicleSuggestionKind.NO_SOLUTION);
    }

    private async Task<List<VehicleSuggestionResponse>> GetSuggestionsAsync(DateOnly date, DateTimeOffset? now = null)
    {
        await using var factory = new VehiclesWebApplicationFactory(_postgres.ConnectionString);
        factory.TimeProvider.SetUtcNow(now ?? Now);
        using var client = await LoginAsync(factory, await SeedUserAsync(UserRole.ADMIN));

        var res = await client.GetAsync($"/api/v1/admin/vehicle-suggestions?serviceDate={date:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<List<VehicleSuggestionResponse>>>(JsonOptions);
        Assert.NotNull(body);
        return body.Data;
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"suggest.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        _userIds.Add(user.Id);
        return user;
    }

    private async Task<Guid> SeedStopWithRouteAsync(int? routeDistanceMeters)
    {
        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"SUG_{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            Name = "Trạm test gợi ý xe",
            IsCampus = false,
            IsActive = true,
            Latitude = 10.84,
            Longitude = 106.80,
        };
        await using var db = _postgres.CreateDbContext();
        db.Stops.Add(stop);
        _stopIds.Add(stop.Id);
        if (routeDistanceMeters.HasValue)
        {
            db.StopRoutes.Add(new StopRoute
            {
                StopId = stop.Id,
                DistanceMeters = routeDistanceMeters.Value,
                DurationSeconds = 1200,
                Geometry = "[[106.80,10.84],[106.81,10.8412]]",
                Source = "MANUAL",
                ComputedAt = DateTimeOffset.UtcNow,
            });
        }

        await db.SaveChangesAsync();
        return stop.Id;
    }

    private async Task<Vehicle> SeedVehicleAsync(
        int capacity,
        decimal? fuel = null,
        decimal? speed = 30m,
        bool isActive = true,
        Guid? assignedStopId = null)
    {
        var plate = $"51S-{Guid.NewGuid():N}"[..18].ToUpperInvariant();
        var vehicle = new Vehicle
        {
            Id = Guid.NewGuid(),
            Name = $"Xe {plate}",
            LicensePlate = plate,
            Color = "Cam",
            Capacity = capacity,
            AssignedStopId = assignedStopId,
            IsActive = isActive,
            FuelConsumptionLitersPer100Km = fuel,
            AverageSpeedKmh = speed,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = _postgres.CreateDbContext();
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync();
        _vehicleIds.Add(vehicle.Id);
        return vehicle;
    }

    private async Task<Trip> SeedTripAsync(
        DateOnly date,
        Guid externalStopId,
        TripStatus status,
        Vehicle vehicle,
        int capacity,
        int booked,
        int waitlisted = 0,
        string slotKey = "SLOT_1_MORNING")
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-SUG-{Guid.NewGuid():N}"[..24],
            ServiceDate = date,
            SlotKey = slotKey,
            Direction = TripDirection.TO_CAMPUS,
            OriginStopId = externalStopId,
            DestinationStopId = StopConfiguration.FptuHcmId,
            DepartureTime = new DateTimeOffset(date.ToDateTime(new TimeOnly(6, 0)), VietnamOffset).ToUniversalTime(),
            Capacity = capacity,
            AvailableSeats = capacity - booked,
            NextQueueSeq = waitlisted + 1,
            VehicleId = vehicle.Id,
            VehicleLabel = $"{vehicle.Name} ({vehicle.LicensePlate})",
            Status = status,
            CreatedBy = admin.Id,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        await using var db = _postgres.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        _tripIds.Add(trip.Id);

        for (var i = 1; i <= waitlisted; i++)
        {
            var student = await SeedUserAsync(UserRole.STUDENT);
            db.Bookings.Add(new Booking
            {
                Id = Guid.NewGuid(),
                TripId = trip.Id,
                StudentId = student.Id,
                ServiceDate = date,
                SlotKey = slotKey,
                Direction = trip.Direction,
                Status = BookingStatus.WAITLISTED,
                QueueSeq = i,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
        }

        await db.SaveChangesAsync();
        return trip;
    }

    private static async Task<HttpClient> LoginAsync(VehiclesWebApplicationFactory factory, User user)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/v1/auth/dev-login", new DevLoginRequest(user.Email));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>(JsonOptions);
        Assert.NotNull(body);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.Data.AccessToken);
        return client;
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, string expectedCode)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal(expectedCode, root.GetProperty("error").GetProperty("code").GetString());
    }
}

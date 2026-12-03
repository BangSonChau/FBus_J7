using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Infrastructure.Configurations;
using FBus.Api.Infrastructure.Entities;
using FBus.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FBus.Tests.Features.Trips;

[Collection(PostgresCollection.Name)]
public sealed class TripsIntegrationTests(PostgresFixture postgres)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly PostgresFixture _postgres = postgres;

    [Fact]
    public async Task SearchTrips_WithoutTokenOrMalformedToken_Returns401UnauthorizedEnvelope()
    {
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();

        var noTokenResponse = await client.GetAsync("/api/v1/trips?date=2026-12-20");
        Assert.Equal(HttpStatusCode.Unauthorized, noTokenResponse.StatusCode);
        await AssertErrorEnvelopeAsync(noTokenResponse, ErrorCodes.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-valid-jwt");
        var badTokenResponse = await client.GetAsync("/api/v1/trips?date=2026-12-20");
        Assert.Equal(HttpStatusCode.Unauthorized, badTokenResponse.StatusCode);
        await AssertErrorEnvelopeAsync(badTokenResponse, ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData("/api/v1/trips")]
    [InlineData("/api/v1/trips?date=")]
    [InlineData("/api/v1/trips?date=01-12-2026")]
    [InlineData("/api/v1/trips?date=2026/12/01")]
    [InlineData("/api/v1/trips?date=2026-02-30")]
    [InlineData("/api/v1/trips?date=not-a-date")]
    [InlineData("/api/v1/trips?date=2026-12-20&direction=INVALID")]
    [InlineData("/api/v1/trips?date=2026-12-20&originStopId=not-a-guid")]
    public async Task SearchTrips_MissingOrInvalidQueryParams_Returns400ValidationErrorEnvelope(string url)
    {
        var student = await SeedUserAsync(UserRole.STUDENT);
        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertErrorEnvelopeAsync(response, ErrorCodes.ValidationError);
    }

    [Theory]
    [InlineData(UserRole.STUDENT)]
    [InlineData(UserRole.COORDINATOR)]
    [InlineData(UserRole.ADMIN)]
    public async Task SearchTrips_AllAuthenticatedRoles_CanCallEndpoint(UserRole role)
    {
        var user = await SeedUserAsync(role);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var targetDate = new DateOnly(2027, 1, 15);
        await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_1_MORNING",
            TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId,
            StopConfiguration.FptuHcmId,
            new TimeOnly(6, 45));

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, user.Email));

        var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var envelope = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(envelope);
        Assert.True(envelope.Success);
        Assert.NotEmpty(envelope.Data);
    }

    [Theory]
    [InlineData(UserRole.STUDENT, false)]
    [InlineData(UserRole.STUDENT, true)]
    [InlineData(UserRole.COORDINATOR, false)]
    [InlineData(UserRole.COORDINATOR, true)]
    [InlineData(UserRole.ADMIN, false)]
    public async Task SearchTrips_DraftTrip_IsHiddenUnlessAdminAsksIncludeDraft(UserRole role, bool includeDraft)
    {
        var caller = await SeedUserAsync(role);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var targetDate = new DateOnly(2027, 6, 21);
        var openTrip = await SeedTripAsync(
            admin.Id, targetDate, "SLOT_1_MORNING", TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId, StopConfiguration.FptuHcmId, new TimeOnly(6, 0));
        var draftTrip = await SeedTripAsync(
            admin.Id, targetDate, "SLOT_1_MORNING", TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId, StopConfiguration.FptuHcmId, new TimeOnly(6, 15),
            status: TripStatus.DRAFT);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, caller.Email));

        var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}&includeDraft={includeDraft.ToString().ToLowerInvariant()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Contains(body.Data, t => t.Id == openTrip.Id);
        Assert.DoesNotContain(body.Data, t => t.Id == draftTrip.Id);
    }

    [Fact]
    public async Task SearchTrips_AdminWithIncludeDraft_ReturnsDraftTripWithDraftStatus()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var targetDate = new DateOnly(2027, 6, 22);
        var draftTrip = await SeedTripAsync(
            admin.Id, targetDate, "SLOT_1_MORNING", TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId, StopConfiguration.FptuHcmId, new TimeOnly(6, 15),
            status: TripStatus.DRAFT);

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, admin.Email));

        var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}&includeDraft=true");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(body);
        var item = Assert.Single(body.Data, t => t.Id == draftTrip.Id);
        Assert.Equal(TripStatus.DRAFT, item.Status);
    }

    [Fact]
    public async Task SearchTrips_ReturnsSpecFieldsSortedByDepartureTimeAndFiltersCorrectly()
    {
        var student = await SeedUserAsync(UserRole.STUDENT);
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var targetDate = new DateOnly(2027, 2, 10);
        var otherDate = targetDate.AddDays(1);

        // Cố tình insert chuyến chiều trước chuyến sáng để xác nhận kết quả sắp xếp theo departureTime.
        var eveningTrip = await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_4_EVENING",
            TripDirection.FROM_CAMPUS,
            StopConfiguration.FptuHcmId,
            StopConfiguration.DhGtvtId,
            new TimeOnly(17, 30),
            capacity: 45,
            availableSeats: 20,
            vehicleLabel: "F-Bus 03 (51B-333.33)",
            status: TripStatus.LOCKED);

        var morningTrip = await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_1_MORNING",
            TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId,
            StopConfiguration.FptuHcmId,
            new TimeOnly(6, 45),
            capacity: 45,
            availableSeats: 3,
            vehicleLabel: "F-Bus 01 (51B-123.45)",
            status: TripStatus.OPEN);

        var midTrip = await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_2_NOON",
            TripDirection.TO_CAMPUS,
            StopConfiguration.VinhomesId,
            StopConfiguration.FptuHcmId,
            new TimeOnly(12, 15),
            capacity: 30,
            availableSeats: 0,
            vehicleLabel: "F-Bus 02 (51B-222.22)",
            status: TripStatus.OPEN);

        await SeedTripAsync(
            admin.Id,
            otherDate,
            "SLOT_1_MORNING",
            TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId,
            StopConfiguration.FptuHcmId,
            new TimeOnly(6, 45));

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, student.Email));

        var allRes = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, allRes.StatusCode);
        var allBody = await allRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(allBody);
        Assert.Equal(3, allBody.Data.Count);
        Assert.Equal([morningTrip.Id, midTrip.Id, eveningTrip.Id], allBody.Data.Select(t => t.Id));

        var first = allBody.Data[0];
        Assert.Equal(morningTrip.TripCode, first.TripCode);
        Assert.Equal(targetDate, first.ServiceDate);
        Assert.Equal("SLOT_1_MORNING", first.SlotKey);
        Assert.Equal(TripDirection.TO_CAMPUS, first.Direction);
        Assert.Equal(StopConfiguration.KtxDhqgId, first.OriginStop.Id);
        Assert.Equal("KTX_DHQG", first.OriginStop.Code);
        Assert.Equal(StopConfiguration.FptuHcmId, first.DestinationStop.Id);
        Assert.Equal("FPTU_HCM", first.DestinationStop.Code);
        Assert.Equal(morningTrip.DepartureTime, first.DepartureTime);
        Assert.Equal("F-Bus 01 (51B-123.45)", first.VehicleLabel);
        Assert.Equal(45, first.Capacity);
        Assert.Equal(3, first.AvailableSeats);
        Assert.Equal(0, first.WaitlistCount);
        Assert.Equal(TripStatus.OPEN, first.Status);
        Assert.Null(first.MyBooking);

        // Lọc theo direction + originStopId + destinationStopId + slotKey
        var filteredUrl =
            $"/api/v1/trips?date={targetDate:yyyy-MM-dd}" +
            $"&direction={TripDirection.TO_CAMPUS}" +
            $"&originStopId={StopConfiguration.VinhomesId}" +
            $"&destinationStopId={StopConfiguration.FptuHcmId}" +
            "&slotKey=SLOT_2_NOON";
        var filteredRes = await client.GetAsync(filteredUrl);
        Assert.Equal(HttpStatusCode.OK, filteredRes.StatusCode);
        var filteredBody = await filteredRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(filteredBody);
        var matched = Assert.Single(filteredBody.Data);
        Assert.Equal(midTrip.Id, matched.Id);
    }

    [Fact]
    public async Task SearchTrips_ComputesWaitlistCountAndCallerMyBookingWithDynamicWaitlistPosition()
    {
        var caller = await SeedUserAsync(UserRole.STUDENT);
        var other1 = await SeedUserAsync(UserRole.STUDENT);
        var other2 = await SeedUserAsync(UserRole.STUDENT);
        var other3 = await SeedUserAsync(UserRole.STUDENT);
        var admin = await SeedUserAsync(UserRole.ADMIN);

        var targetDate = new DateOnly(2027, 3, 20);

        var confirmedTrip = await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_1_MORNING",
            TripDirection.TO_CAMPUS,
            StopConfiguration.KtxDhqgId,
            StopConfiguration.FptuHcmId,
            new TimeOnly(6, 45),
            capacity: 45,
            availableSeats: 44);

        var waitlistedTrip = await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_2_NOON",
            TripDirection.TO_CAMPUS,
            StopConfiguration.VinhomesId,
            StopConfiguration.FptuHcmId,
            new TimeOnly(12, 15),
            capacity: 1,
            availableSeats: 0);

        var historyOnlyTrip = await SeedTripAsync(
            admin.Id,
            targetDate,
            "SLOT_4_EVENING",
            TripDirection.FROM_CAMPUS,
            StopConfiguration.FptuHcmId,
            StopConfiguration.DhGtvtId,
            new TimeOnly(17, 30),
            capacity: 45,
            availableSeats: 45);

        Guid callerConfirmedId;
        Guid callerWaitlistedId;
        await using (var db = _postgres.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;

            var confirmedBooking = new Booking
            {
                Id = Guid.NewGuid(),
                TripId = confirmedTrip.Id,
                StudentId = caller.Id,
                ServiceDate = confirmedTrip.ServiceDate,
                SlotKey = confirmedTrip.SlotKey,
                Direction = confirmedTrip.Direction,
                Status = BookingStatus.CONFIRMED,
                CreatedAt = now,
                UpdatedAt = now,
            };
            callerConfirmedId = confirmedBooking.Id;

            // Chuyến waitlistedTrip: other1 giữ ghế CONFIRMED; queue_seq=1 đã CANCELLED; other2 ở queue_seq=2; caller ở queue_seq=3; other3 EXPIRED.
            // ⇒ waitlistCount = 2 (other2 + caller), và waitlistPosition của caller = 2.
            var callerWaitlisted = new Booking
            {
                Id = Guid.NewGuid(),
                TripId = waitlistedTrip.Id,
                StudentId = caller.Id,
                ServiceDate = waitlistedTrip.ServiceDate,
                SlotKey = waitlistedTrip.SlotKey,
                Direction = waitlistedTrip.Direction,
                Status = BookingStatus.WAITLISTED,
                QueueSeq = 3,
                CreatedAt = now,
                UpdatedAt = now,
            };
            callerWaitlistedId = callerWaitlisted.Id;

            db.Bookings.AddRange(
                confirmedBooking,
                new Booking
                {
                    Id = Guid.NewGuid(),
                    TripId = waitlistedTrip.Id,
                    StudentId = other1.Id,
                    ServiceDate = waitlistedTrip.ServiceDate,
                    SlotKey = waitlistedTrip.SlotKey,
                    Direction = waitlistedTrip.Direction,
                    Status = BookingStatus.CONFIRMED,
                    CreatedAt = now,
                    UpdatedAt = now,
                },
                new Booking
                {
                    Id = Guid.NewGuid(),
                    TripId = waitlistedTrip.Id,
                    StudentId = other3.Id,
                    ServiceDate = waitlistedTrip.ServiceDate,
                    SlotKey = waitlistedTrip.SlotKey,
                    Direction = waitlistedTrip.Direction,
                    Status = BookingStatus.CANCELLED,
                    CancelledAt = now,
                    CreatedAt = now,
                    UpdatedAt = now,
                },
                new Booking
                {
                    Id = Guid.NewGuid(),
                    TripId = waitlistedTrip.Id,
                    StudentId = other2.Id,
                    ServiceDate = waitlistedTrip.ServiceDate,
                    SlotKey = waitlistedTrip.SlotKey,
                    Direction = waitlistedTrip.Direction,
                    Status = BookingStatus.WAITLISTED,
                    QueueSeq = 2,
                    CreatedAt = now,
                    UpdatedAt = now,
                },
                callerWaitlisted,
                new Booking
                {
                    Id = Guid.NewGuid(),
                    TripId = historyOnlyTrip.Id,
                    StudentId = caller.Id,
                    ServiceDate = historyOnlyTrip.ServiceDate,
                    SlotKey = historyOnlyTrip.SlotKey,
                    Direction = historyOnlyTrip.Direction,
                    Status = BookingStatus.CANCELLED,
                    CancelledAt = now,
                    CreatedAt = now,
                    UpdatedAt = now,
                });

            await db.SaveChangesAsync();
        }

        await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await DevLoginTokenAsync(client, caller.Email));

        var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
        Assert.NotNull(body);
        Assert.Equal(3, body.Data.Count);

        var confirmedItem = body.Data.Single(t => t.Id == confirmedTrip.Id);
        Assert.Equal(0, confirmedItem.WaitlistCount);
        Assert.NotNull(confirmedItem.MyBooking);
        Assert.Equal(callerConfirmedId, confirmedItem.MyBooking.Id);
        Assert.Equal(BookingStatus.CONFIRMED, confirmedItem.MyBooking.Status);
        Assert.Null(confirmedItem.MyBooking.WaitlistPosition);

        var waitlistedItem = body.Data.Single(t => t.Id == waitlistedTrip.Id);
        Assert.Equal(2, waitlistedItem.WaitlistCount);
        Assert.NotNull(waitlistedItem.MyBooking);
        Assert.Equal(callerWaitlistedId, waitlistedItem.MyBooking.Id);
        Assert.Equal(BookingStatus.WAITLISTED, waitlistedItem.MyBooking.Status);
        Assert.Equal(2, waitlistedItem.MyBooking.WaitlistPosition);

        // Vé CANCELLED không phải vé active ⇒ myBooking = null
        var historyItem = body.Data.Single(t => t.Id == historyOnlyTrip.Id);
        Assert.Null(historyItem.MyBooking);
    }

    [Fact]
    public async Task SearchTrips_StopWithRoute_ReturnsEstimatedArrival()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var targetDate = new DateOnly(2031, 4, 1);
        const int durationSeconds = 1230;
        var customStop = await SeedCustomStopAsync(latitude: 10.84, longitude: 106.80);

        try
        {
            await SeedStopRouteAsync(customStop.Id, durationSeconds);
            var toCampus = await SeedTripAsync(
                admin.Id,
                targetDate,
                "SLOT_1_MORNING",
                TripDirection.TO_CAMPUS,
                customStop.Id,
                StopConfiguration.FptuHcmId,
                new TimeOnly(6, 0));
            var fromCampus = await SeedTripAsync(
                admin.Id,
                targetDate,
                "SLOT_5_AFTERNOON",
                TripDirection.FROM_CAMPUS,
                StopConfiguration.FptuHcmId,
                customStop.Id,
                new TimeOnly(17, 0));

            await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
            using var client = factory.CreateClient();
            var token = await DevLoginTokenAsync(client, student.Email);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
            Assert.NotNull(body);
            Assert.Equal(2, body.Data.Count);

            var toItem = body.Data.Single(t => t.Id == toCampus.Id);
            Assert.Equal(toCampus.DepartureTime.AddSeconds(durationSeconds), toItem.EstimatedArrivalTime);

            var fromItem = body.Data.Single(t => t.Id == fromCampus.Id);
            Assert.Equal(fromCampus.DepartureTime.AddSeconds(durationSeconds), fromItem.EstimatedArrivalTime);
        }
        finally
        {
            await CleanupStopAndTripsAsync(customStop.Id);
        }
    }

    [Theory]
    [InlineData(30, 540)] // 4500 m ÷ 30 km/h = 540 giây, khác thời gian tuyến 1230 giây
    [InlineData(null, 1230)] // xe chưa khai báo vận tốc -> dùng thời gian tuyến (BR-28)
    public async Task SearchTrips_EstimatedArrival_UsesVehicleSpeedWhenPresentElseRouteDuration(
        int? speedKmh,
        int expectedSeconds)
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var targetDate = new DateOnly(2031, 5, 1);
        var customStop = await SeedCustomStopAsync(latitude: 10.84, longitude: 106.80);
        var vehicle = await TripTestSupport.SeedVehicleAsync(
            _postgres, backup: true, averageSpeedKmh: speedKmh);

        try
        {
            await SeedStopRouteAsync(customStop.Id, durationSeconds: 1230);
            var trip = await SeedTripAsync(
                admin.Id,
                targetDate,
                "SLOT_1_MORNING",
                TripDirection.TO_CAMPUS,
                customStop.Id,
                StopConfiguration.FptuHcmId,
                new TimeOnly(6, 0),
                vehicleId: vehicle.Id);

            await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
            using var client = factory.CreateClient();
            var token = await DevLoginTokenAsync(client, student.Email);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
            Assert.NotNull(body);
            var item = body.Data.Single(t => t.Id == trip.Id);
            Assert.Equal(trip.DepartureTime.AddSeconds(expectedSeconds), item.EstimatedArrivalTime);
        }
        finally
        {
            await CleanupStopAndTripsAsync(customStop.Id);
            await using var db = _postgres.CreateDbContext();
            await db.Vehicles.Where(v => v.Id == vehicle.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task SearchTrips_StopWithoutRoute_ReturnsNullEstimatedArrival()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var targetDate = new DateOnly(2031, 4, 2);
        var customStop = await SeedCustomStopAsync();

        try
        {
            var trip = await SeedTripAsync(
                admin.Id,
                targetDate,
                "SLOT_1_MORNING",
                TripDirection.TO_CAMPUS,
                customStop.Id,
                StopConfiguration.FptuHcmId,
                new TimeOnly(6, 15));

            await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
            using var client = factory.CreateClient();
            var token = await DevLoginTokenAsync(client, student.Email);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
            Assert.NotNull(body);
            var item = body.Data.Single(t => t.Id == trip.Id);
            Assert.Null(item.EstimatedArrivalTime);
        }
        finally
        {
            await CleanupStopAndTripsAsync(customStop.Id);
        }
    }

    [Fact]
    public async Task SearchTrips_AfterCoordinatesChange_ArrivalDisappears()
    {
        var admin = await SeedUserAsync(UserRole.ADMIN);
        var student = await SeedUserAsync(UserRole.STUDENT);
        var targetDate = new DateOnly(2031, 4, 3);
        const int durationSeconds = 900;
        var customStop = await SeedCustomStopAsync(latitude: 10.84, longitude: 106.80);

        try
        {
            await SeedStopRouteAsync(customStop.Id, durationSeconds);
            var trip = await SeedTripAsync(
                admin.Id,
                targetDate,
                "SLOT_1_MORNING",
                TripDirection.TO_CAMPUS,
                customStop.Id,
                StopConfiguration.FptuHcmId,
                new TimeOnly(6, 30));

            await using var factory = new TripsWebApplicationFactory(_postgres.ConnectionString);
            using var client = factory.CreateClient();
            var token = await DevLoginTokenAsync(client, student.Email);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var beforeRes = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");
            Assert.Equal(HttpStatusCode.OK, beforeRes.StatusCode);
            var beforeBody = await beforeRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
            Assert.NotNull(beforeBody);
            Assert.Equal(
                trip.DepartureTime.AddSeconds(durationSeconds),
                beforeBody.Data.Single(t => t.Id == trip.Id).EstimatedArrivalTime);

            // Mô phỏng đổi tọa độ làm tuyến cũ bị xóa khỏi stop_routes.
            await using (var db = _postgres.CreateDbContext())
            {
                await db.Stops
                    .Where(s => s.Id == customStop.Id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.Latitude, 10.85)
                        .SetProperty(x => x.Longitude, 106.81));
                await db.StopRoutes.Where(r => r.StopId == customStop.Id).ExecuteDeleteAsync();
            }

            var afterRes = await client.GetAsync($"/api/v1/trips?date={targetDate:yyyy-MM-dd}");
            Assert.Equal(HttpStatusCode.OK, afterRes.StatusCode);
            var afterBody = await afterRes.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<TripSummaryResponse>>>(JsonOptions);
            Assert.NotNull(afterBody);
            Assert.Null(afterBody.Data.Single(t => t.Id == trip.Id).EstimatedArrivalTime);
        }
        finally
        {
            await CleanupStopAndTripsAsync(customStop.Id);
        }
    }

    private async Task<User> SeedUserAsync(UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"trips.{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}@gmail.com",
            FullName = $"Test {role}",
            Role = role,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var db = _postgres.CreateDbContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Trip> SeedTripAsync(
        Guid createdBy,
        DateOnly serviceDate,
        string slotKey,
        TripDirection direction,
        Guid originStopId,
        Guid destinationStopId,
        TimeOnly departureLocalTime,
        int capacity = 45,
        int availableSeats = 45,
        string? vehicleLabel = "F-Bus Test",
        TripStatus status = TripStatus.OPEN,
        Guid? vehicleId = null)
    {
        var now = DateTimeOffset.UtcNow;
        var departureTime = new DateTimeOffset(serviceDate.ToDateTime(departureLocalTime), VietnamOffset).ToUniversalTime();
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TripCode = $"FB-TEST-{Guid.NewGuid():N}"[..24],
            ServiceDate = serviceDate,
            SlotKey = slotKey,
            Direction = direction,
            OriginStopId = originStopId,
            DestinationStopId = destinationStopId,
            DepartureTime = departureTime,
            Capacity = capacity,
            AvailableSeats = availableSeats,
            VehicleId = vehicleId,
            VehicleLabel = vehicleLabel,
            Status = status,
            CreatedBy = createdBy,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var db = _postgres.CreateDbContext();
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        return trip;
    }

    private async Task<Stop> SeedCustomStopAsync(double? latitude = null, double? longitude = null)
    {
        var stop = new Stop
        {
            Id = Guid.NewGuid(),
            Code = $"TRPST_{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            Name = "Trạm test ETA",
            Address = "Thủ Đức",
            IsCampus = false,
            IsActive = true,
            Latitude = latitude,
            Longitude = longitude,
        };

        await using var db = _postgres.CreateDbContext();
        db.Stops.Add(stop);
        await db.SaveChangesAsync();
        return stop;
    }

    private async Task SeedStopRouteAsync(Guid stopId, int durationSeconds)
    {
        await using var db = _postgres.CreateDbContext();
        db.StopRoutes.Add(new StopRoute
        {
            StopId = stopId,
            DistanceMeters = 4500,
            DurationSeconds = durationSeconds,
            Geometry = "[[106.80,10.84],[106.81,10.8412]]",
            Source = "MANUAL",
            ComputedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private async Task CleanupStopAndTripsAsync(Guid stopId)
    {
        await using var db = _postgres.CreateDbContext();
        await db.Trips
            .Where(t => t.OriginStopId == stopId || t.DestinationStopId == stopId)
            .ExecuteDeleteAsync();
        await db.StopRoutes
            .Where(r => r.StopId == stopId)
            .ExecuteDeleteAsync();
        await db.Stops
            .Where(s => s.Id == stopId)
            .ExecuteDeleteAsync();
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

using System.Globalization;
using FBus.Api.Common;
using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Features.Vehicles.Options;
using FBus.Api.Features.Vehicles.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.Extensions.Options;

namespace FBus.Api.Features.Vehicles.Services;

/// <summary>Gợi ý đổi xe cho Admin (BR-29, BR-30): tính theo yêu cầu, không ghi dữ liệu, không tự đổi xe.</summary>
public sealed class VehicleSuggestionService(
    VehicleRepository repository,
    IOptions<FleetOptions> options,
    TimeProvider timeProvider)
{
    // Mỗi người được cứu khỏi hàng chờ "đáng" hơn mọi chênh lệch tiền xăng (vài trăm nghìn đồng).
    // Tiền in theo kiểu Việt Nam (3.960), không theo culture của máy chủ (3,960).
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    private const double RescueWeight = 1e9;
    // Ô không hợp lệ trong ma trận gán; lớn hơn mọi chi phí thật nhưng đủ nhỏ để double không mất độ chính xác.
    private const double Forbidden = 1e12;
    private static readonly TimeSpan LockBeforeDeparture = TimeSpan.FromHours(12);

    private readonly VehicleRepository _repository = repository;
    private readonly FleetOptions _options = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<IReadOnlyList<VehicleSuggestionResponse>> GetSuggestionsAsync(
        DateOnly? serviceDate,
        CancellationToken ct = default)
    {
        if (serviceDate is null)
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Phải truyền serviceDate theo định dạng yyyy-MM-dd.",
                new { field = "serviceDate" });
        }

        var data = await _repository.GetSuggestionDataAsync(serviceDate.Value, ct);
        var now = _timeProvider.GetUtcNow();
        var suggestions = new List<(DateTimeOffset Departure, VehicleSuggestionResponse Item)>();

        foreach (var group in data.Trips.GroupBy(t => (t.SlotKey, t.Direction)))
        {
            // Xe đang gắn bất kỳ chuyến chưa hủy nào trong nhóm (kể cả DRAFT) sẽ vi phạm ràng buộc BR-09/VEHICLE_CONFLICT.
            var busy = group.Where(t => t.VehicleId.HasValue).Select(t => t.VehicleId!.Value).ToHashSet();
            var free = data.CandidateVehicles.Where(v => !busy.Contains(v.Id)).ToList();

            var rows = group
                .Where(t => t.Status is TripStatus.OPEN or TripStatus.LOCKED)
                .Select(t => BuildRow(t, data, now))
                .OfType<TripRow>()
                .ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            if (free.Count == 0)
            {
                foreach (var row in rows.Where(r => r.Mode == SuggestionMode.Rescue))
                {
                    suggestions.Add((row.Trip.DepartureTime, ToNoSolutionResponse(row)));
                }

                continue;
            }

            // Cột 0..m-1: xe rảnh; cột m+i: "giữ xe hiện tại" của riêng hàng i. Nhờ vậy kết quả không bao giờ tệ hơn hiện trạng.
            var m = free.Count;
            var cost = new double[rows.Count, m + rows.Count];
            var candidates = new CandidateOption?[rows.Count, m];
            for (var i = 0; i < rows.Count; i++)
            {
                for (var j = 0; j < m + rows.Count; j++)
                {
                    cost[i, j] = Forbidden;
                }

                cost[i, m + i] = rows[i].KeepCost;
                for (var j = 0; j < m; j++)
                {
                    var option = Evaluate(rows[i], free[j]);
                    if (option is not null)
                    {
                        candidates[i, j] = option;
                        cost[i, j] = option.Cost;
                    }
                }
            }

            var assignment = AssignmentSolver.Solve(cost);
            for (var i = 0; i < rows.Count; i++)
            {
                if (assignment[i] < m && candidates[i, assignment[i]] is { } chosen)
                {
                    suggestions.Add((rows[i].Trip.DepartureTime, ToResponse(rows[i], free[assignment[i]], chosen)));
                }
                else if (rows[i].Mode == SuggestionMode.Rescue)
                {
                    suggestions.Add((rows[i].Trip.DepartureTime, ToNoSolutionResponse(rows[i])));
                }
            }
        }

        return suggestions
            .OrderBy(s => s.Departure)
            .ThenBy(s => s.Item.TripCode, StringComparer.Ordinal)
            .Select(s => s.Item)
            .ToList();
    }

    private TripRow? BuildRow(Trip trip, VehicleSuggestionData data, DateTimeOffset now)
    {
        var externalStopId = trip.Direction == TripDirection.TO_CAMPUS ? trip.OriginStopId : trip.DestinationStopId;
        if (!data.RoutesByStop.TryGetValue(externalStopId, out var route))
        {
            return null; // Thiếu tuyến đã lưu: không đoán (BR-28).
        }

        var booked = trip.Capacity - trip.AvailableSeats;
        var stats = data.BookingStatsByTrip.GetValueOrDefault(trip.Id);
        var confirmed = Math.Max(booked, stats?.ConfirmedCount ?? 0);
        var waitlist = stats?.WaitlistedCount ?? 0;
        var eligibleWaitlist = stats is not null
            ? stats.WaitlistBannedUntils.Count(until => !until.HasValue || until.Value <= now)
            : 0;

        var distanceKm = route.DistanceMeters / 1000.0;
        var canPromoteWaitlist = trip.Status == TripStatus.OPEN && now < trip.DepartureTime - LockBeforeDeparture;

        if (canPromoteWaitlist && waitlist > 0)
        {
            return new TripRow(
                trip,
                SuggestionMode.Rescue,
                booked,
                confirmed,
                waitlist,
                eligibleWaitlist,
                canPromoteWaitlist,
                distanceKm,
                route.DurationSeconds,
                0,
                0);
        }

        var current = trip.Vehicle;
        if (current?.FuelConsumptionLitersPer100Km is not { } fuel || current.AverageSpeedKmh is null)
        {
            return null; // Xe hiện tại thiếu thông số: không có cơ sở so sánh chi phí.
        }

        var currentCost = FuelCost(distanceKm, fuel);
        var required = trip.Status == TripStatus.OPEN
            ? Math.Max(booked + 2, (int)Math.Ceiling(booked * (1m + _options.SeatHeadroomRatio)))
            : booked;
        return new TripRow(
            trip,
            SuggestionMode.FuelSaving,
            booked,
            confirmed,
            waitlist,
            eligibleWaitlist,
            canPromoteWaitlist,
            distanceKm,
            route.DurationSeconds,
            currentCost,
            required);
    }

    private CandidateOption? Evaluate(TripRow row, Vehicle vehicle)
    {
        var externalStopId = row.Trip.Direction == TripDirection.TO_CAMPUS
            ? row.Trip.OriginStopId
            : row.Trip.DestinationStopId;
        if ((vehicle.AssignedStopId is not null && vehicle.AssignedStopId != externalStopId)
            || vehicle.Capacity < row.Booked
            || vehicle.FuelConsumptionLitersPer100Km is not { } fuel)
        {
            return null;
        }

        var candidateCost = FuelCost(row.DistanceKm, fuel);
        if (row.Mode == SuggestionMode.Rescue)
        {
            if (vehicle.Capacity <= row.Trip.Capacity)
            {
                return null;
            }

            var rescued = row.CanPromoteWaitlist
                ? Math.Min(row.EligibleWaitlist, vehicle.Capacity - row.Booked)
                : 0;
            return new CandidateOption(candidateCost - (rescued * RescueWeight), candidateCost, rescued);
        }

        var saving = row.KeepCost - candidateCost;
        if (vehicle.Capacity < row.RequiredSeats
            || saving <= 0
            || (decimal)(saving / row.KeepCost) < _options.MinSavingRatio)
        {
            return null;
        }

        return new CandidateOption(candidateCost, candidateCost, 0);
    }

    private double FuelCost(double distanceKm, decimal litersPer100Km) =>
        distanceKm * (double)litersPer100Km / 100.0 * (double)_options.FuelPricePerLiter;

    private VehicleSuggestionResponse ToResponse(TripRow row, Vehicle suggested, CandidateOption chosen)
    {
        var current = ToVehicleDto(row.Trip.Vehicle);
        var target = new SuggestedVehicleDto(suggested.Id, suggested.Name, suggested.LicensePlate, suggested.Capacity);

        var beforeSnapshot = BuildBeforeSnapshot(row, current);
        var afterFuelCost = (long)Math.Round(chosen.FuelCost);
        long? deltaFuelCost = beforeSnapshot.FuelCostVnd.HasValue ? afterFuelCost - beforeSnapshot.FuelCostVnd.Value : null;

        var afterEta = EstimateArrival(row.Trip.DepartureTime, row.DistanceKm, row.RouteDurationSeconds, suggested.AverageSpeedKmh);
        var deltaEtaMinutes = (int)Math.Round((afterEta - beforeSnapshot.EstimatedArrivalTime).TotalMinutes);

        var afterServed = row.Confirmed + chosen.Rescued;
        var totalPassengers = row.Confirmed + row.Waitlist;

        var afterSnapshot = new SuggestionSnapshotDto(
            target,
            afterServed,
            Math.Max(0, row.Waitlist - chosen.Rescued),
            afterServed,
            Math.Max(0, totalPassengers - afterServed),
            afterFuelCost,
            afterEta);

        var delta = new SuggestionDeltaDto(
            afterServed - beforeSnapshot.ServedCount,
            deltaFuelCost,
            deltaEtaMinutes);

        var etaWarning = BuildEtaWarning(row.DistanceKm, row.RouteDurationSeconds, suggested.AverageSpeedKmh);
        var comparison = new SuggestionComparisonDto(beforeSnapshot, afterSnapshot, delta, etaWarning);

        if (row.Mode == SuggestionMode.Rescue)
        {
            var costNote = deltaFuelCost is > 0
                ? string.Create(VietnameseCulture, $", tốn thêm ~{deltaFuelCost.Value:N0} đ để phục vụ thêm {chosen.Rescued} sinh viên")
                : string.Empty;
            var reason = $"Đang có {row.Waitlist} người trong hàng chờ; xe {suggested.Capacity} chỗ giúp {chosen.Rescued} người có chỗ{costNote}.";
            return new VehicleSuggestionResponse(
                row.Trip.Id, row.Trip.TripCode, VehicleSuggestionKind.WAITLIST_RESCUE, current, target, reason, null, comparison);
        }

        var savingVnd = deltaFuelCost.HasValue ? -deltaFuelCost.Value : (long)Math.Round(row.KeepCost - chosen.FuelCost);
        var percent = row.KeepCost > 0 ? (row.KeepCost - chosen.FuelCost) / row.KeepCost * 100 : 0;
        var fuelReason =
            $"Chuyến có {row.Booked} vé; xe {suggested.Capacity} chỗ vẫn chừa {suggested.Capacity - row.Booked} ghế, tiết kiệm khoảng {percent:0}% tiền xăng.";
        return new VehicleSuggestionResponse(
            row.Trip.Id,
            row.Trip.TripCode,
            VehicleSuggestionKind.FUEL_SAVING,
            current,
            target,
            fuelReason,
            savingVnd,
            comparison);
    }

    private VehicleSuggestionResponse ToNoSolutionResponse(TripRow row)
    {
        var current = ToVehicleDto(row.Trip.Vehicle);
        var beforeSnapshot = BuildBeforeSnapshot(row, current);
        var etaWarning = BuildEtaWarning(row.DistanceKm, row.RouteDurationSeconds, row.Trip.Vehicle?.AverageSpeedKmh);
        var comparison = new SuggestionComparisonDto(beforeSnapshot, null, null, etaWarning);
        var shortage = Math.Max(1, row.Booked + row.Waitlist - row.Trip.Capacity);
        var reason = $"Có {row.Waitlist} người chờ nhưng không còn xe trống đủ chỗ: thiếu {shortage} ghế.";
        return new VehicleSuggestionResponse(
            row.Trip.Id,
            row.Trip.TripCode,
            VehicleSuggestionKind.NO_SOLUTION,
            current,
            null,
            reason,
            null,
            comparison);
    }

    private SuggestionSnapshotDto BuildBeforeSnapshot(TripRow row, SuggestedVehicleDto? current)
    {
        long? beforeFuelCost = row.Trip.Vehicle?.FuelConsumptionLitersPer100Km is { } currentFuel
            ? (long)Math.Round(FuelCost(row.DistanceKm, currentFuel))
            : null;
        var beforeEta = EstimateArrival(
            row.Trip.DepartureTime,
            row.DistanceKm,
            row.RouteDurationSeconds,
            row.Trip.Vehicle?.AverageSpeedKmh);
        var beforeServed = row.Confirmed;
        var totalPassengers = row.Confirmed + row.Waitlist;

        return new SuggestionSnapshotDto(
            current,
            row.Confirmed,
            row.Waitlist,
            beforeServed,
            Math.Max(0, totalPassengers - beforeServed),
            beforeFuelCost,
            beforeEta);
    }

    private string? BuildEtaWarning(double distanceKm, int routeDurationSeconds, decimal? averageSpeedKmh)
    {
        if (averageSpeedKmh is not { } speed || speed <= 0)
        {
            return null;
        }

        var speedMinutes = distanceKm / (double)speed * 60.0;
        var routeMinutes = routeDurationSeconds / 60.0;
        var diffMinutes = Math.Abs(speedMinutes - routeMinutes);
        if (diffMinutes <= _options.EtaWarnMinutes)
        {
            return null;
        }

        return $"Giờ đến theo vận tốc xe ({speed:0.#} km/h) lệch ~{Math.Round(diffMinutes):0} phút so với tuyến đường ({Math.Round(routeMinutes):0} phút); kiểm tra lại vận tốc khai báo.";
    }

    private static SuggestedVehicleDto? ToVehicleDto(Vehicle? vehicle) =>
        vehicle is { } v ? new SuggestedVehicleDto(v.Id, v.Name, v.LicensePlate, v.Capacity) : null;

    private static DateTimeOffset EstimateArrival(
        DateTimeOffset departureTime,
        double distanceKm,
        int routeDurationSeconds,
        decimal? averageSpeedKmh)
    {
        if (averageSpeedKmh is { } speed && speed > 0)
        {
            return departureTime + TimeSpan.FromHours(distanceKm / (double)speed);
        }

        return departureTime + TimeSpan.FromSeconds(routeDurationSeconds);
    }

    private enum SuggestionMode
    {
        Rescue,
        FuelSaving,
    }

    private sealed record TripRow(
        Trip Trip,
        SuggestionMode Mode,
        int Booked,
        int Confirmed,
        int Waitlist,
        int EligibleWaitlist,
        bool CanPromoteWaitlist,
        double DistanceKm,
        int RouteDurationSeconds,
        double KeepCost,
        int RequiredSeats);

    private sealed record CandidateOption(double Cost, double FuelCost, int Rescued);
}

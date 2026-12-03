using FBus.Api.Common;
using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Features.Vehicles.Options;
using FBus.Api.Features.Vehicles.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.Extensions.Options;

namespace FBus.Api.Features.Vehicles.Services;

/// <summary>Gợi ý đổi xe cho Admin (BR-29): tính theo yêu cầu, không ghi dữ liệu, không tự đổi xe.</summary>
public sealed class VehicleSuggestionService(
    VehicleRepository repository,
    IOptions<FleetOptions> options,
    TimeProvider timeProvider)
{
    // Mỗi người được cứu khỏi hàng chờ "đáng" hơn mọi chênh lệch tiền xăng (vài trăm nghìn đồng).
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
            if (rows.Count == 0 || free.Count == 0)
            {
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
                if (assignment[i] >= m || candidates[i, assignment[i]] is not { } chosen)
                {
                    continue;
                }

                suggestions.Add((rows[i].Trip.DepartureTime, ToResponse(rows[i], free[assignment[i]], chosen)));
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
        if (!data.RouteDistancesMeters.TryGetValue(externalStopId, out var distanceMeters))
        {
            return null; // Thiếu tuyến đã lưu: không đoán (BR-28).
        }

        var booked = trip.Capacity - trip.AvailableSeats;
        var waitlist = data.WaitlistCounts.GetValueOrDefault(trip.Id);
        var distanceKm = distanceMeters / 1000.0;

        if (trip.Status == TripStatus.OPEN && waitlist > 0 && now < trip.DepartureTime - LockBeforeDeparture)
        {
            return new TripRow(trip, SuggestionMode.Rescue, booked, waitlist, distanceKm, 0, 0);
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
        return new TripRow(trip, SuggestionMode.FuelSaving, booked, waitlist, distanceKm, currentCost, required);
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

            var rescued = Math.Min(row.Waitlist, vehicle.Capacity - row.Booked);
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

    private static VehicleSuggestionResponse ToResponse(TripRow row, Vehicle suggested, CandidateOption chosen)
    {
        var current = row.Trip.Vehicle is { } v
            ? new SuggestedVehicleDto(v.Id, v.Name, v.LicensePlate, v.Capacity)
            : null;
        var target = new SuggestedVehicleDto(suggested.Id, suggested.Name, suggested.LicensePlate, suggested.Capacity);

        if (row.Mode == SuggestionMode.Rescue)
        {
            var reason = $"Đang có {row.Waitlist} người trong hàng chờ; xe {suggested.Capacity} chỗ giúp {chosen.Rescued} người có chỗ.";
            return new VehicleSuggestionResponse(
                row.Trip.Id, row.Trip.TripCode, VehicleSuggestionKind.WAITLIST_RESCUE, current, target, reason, null);
        }

        var saving = row.KeepCost - chosen.FuelCost;
        var percent = saving / row.KeepCost * 100;
        var fuelReason =
            $"Chuyến có {row.Booked} vé; xe {suggested.Capacity} chỗ vẫn chừa {suggested.Capacity - row.Booked} ghế, tiết kiệm khoảng {percent:0}% tiền xăng.";
        return new VehicleSuggestionResponse(
            row.Trip.Id,
            row.Trip.TripCode,
            VehicleSuggestionKind.FUEL_SAVING,
            current,
            target,
            fuelReason,
            (long)Math.Round(saving));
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
        int Waitlist,
        double DistanceKm,
        double KeepCost,
        int RequiredSeats);

    private sealed record CandidateOption(double Cost, double FuelCost, int Rescued);
}

using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Trips.Services;

/// <summary>
/// BR-03: 4 ca học cố định của FPTU (giờ Việt Nam) và khung giờ xuất phát cho phép theo ca + chiều.
/// TO_CAMPUS tính theo giờ bắt đầu ca, FROM_CAMPUS tính theo giờ kết thúc ca.
/// </summary>
public static class TripSlotSchedule
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly Dictionary<string, (TimeOnly Start, TimeOnly End)> Slots = new()
    {
        ["SLOT_1_MORNING"] = (new TimeOnly(7, 0), new TimeOnly(9, 15)),
        ["SLOT_2_MORNING"] = (new TimeOnly(9, 30), new TimeOnly(11, 45)),
        ["SLOT_3_AFTERNOON"] = (new TimeOnly(12, 30), new TimeOnly(14, 45)),
        ["SLOT_4_EVENING"] = (new TimeOnly(15, 0), new TimeOnly(17, 15)),
    };

    public static bool IsKnown(string slotKey) => Slots.ContainsKey(slotKey);

    /// <summary>TO_CAMPUS: [start − 90p, start − 30p]; FROM_CAMPUS: [end + 15p, end + 60p]. Hai đầu đều hợp lệ.</summary>
    public static (TimeOnly From, TimeOnly To) DepartureWindow(string slotKey, TripDirection direction)
    {
        var (start, end) = Slots[slotKey];
        return direction == TripDirection.TO_CAMPUS
            ? (start.AddMinutes(-90), start.AddMinutes(-30))
            : (end.AddMinutes(15), end.AddMinutes(60));
    }

    public static bool IsDepartureAllowed(string slotKey, TripDirection direction, DateTimeOffset departureTime)
    {
        var (from, to) = DepartureWindow(slotKey, direction);
        var local = TimeOnly.FromDateTime(departureTime.ToOffset(VietnamOffset).DateTime);
        return local >= from && local <= to;
    }
}

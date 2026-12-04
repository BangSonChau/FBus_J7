using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Vehicles.Options;

/// <summary>Cấu hình gợi ý đổi xe (BR-29). Giá trị mặc định chỉ là giả định ban đầu, Admin chỉnh trong cấu hình.</summary>
public sealed class FleetOptions
{
    public const string SectionName = "Fleet";

    /// <summary>Giá nhiên liệu (đồng/lít).</summary>
    [Range(1, 1_000_000)]
    public decimal FuelPricePerLiter { get; set; } = 22000m;

    /// <summary>Tỉ lệ chừa chỗ cho người đặt thêm khi gợi ý xe nhỏ hơn cho chuyến OPEN.</summary>
    [Range(0, 5)]
    public decimal SeatHeadroomRatio { get; set; } = 0.2m;

    /// <summary>Chỉ gợi ý tiết kiệm xăng khi tiết kiệm từ mức này trở lên (0,1 = 10%).</summary>
    [Range(0, 1)]
    public decimal MinSavingRatio { get; set; } = 0.1m;

    /// <summary>Ngưỡng lệch giờ đến dự kiến (phút) so với duration_seconds tuyến để cảnh báo (BR-30).</summary>
    [Range(0, 180)]
    public int EtaWarnMinutes { get; set; } = 10;
}

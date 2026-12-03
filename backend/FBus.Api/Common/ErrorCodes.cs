namespace FBus.Api.Common;

/// <summary>Mã lỗi nghiệp vụ — khớp bảng docs/05-API-SPEC.md §1.2. Thêm mã mới ⇒ sửa spec trong cùng PR.</summary>
public static class ErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string ForbiddenRole = "FORBIDDEN_ROLE";
    public const string BookingBanned = "BOOKING_BANNED";
    public const string ResourceNotFound = "RESOURCE_NOT_FOUND";
    public const string TripFull = "TRIP_FULL";
    public const string TargetTripFull = "TARGET_TRIP_FULL";
    public const string SlotConflict = "SLOT_CONFLICT";
    public const string VehicleConflict = "VEHICLE_CONFLICT";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string BookingWindowClosed = "BOOKING_WINDOW_CLOSED";
    public const string CancellationWindowClosed = "CANCELLATION_WINDOW_CLOSED";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
    public const string InternalError = "INTERNAL_ERROR";

    public static int StatusFor(string code) => code switch
    {
        ValidationError => StatusCodes.Status400BadRequest,
        Unauthorized => StatusCodes.Status401Unauthorized,
        ForbiddenRole or BookingBanned => StatusCodes.Status403Forbidden,
        ResourceNotFound => StatusCodes.Status404NotFound,
        TripFull or TargetTripFull or SlotConflict or VehicleConflict or InvalidStateTransition => StatusCodes.Status409Conflict,
        BookingWindowClosed or CancellationWindowClosed => StatusCodes.Status422UnprocessableEntity,
        ServiceUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static string DefaultMessage(string code) => code switch
    {
        ValidationError => "Dữ liệu đầu vào không hợp lệ.",
        Unauthorized => "Bạn chưa đăng nhập hoặc phiên đăng nhập đã hết hạn.",
        ForbiddenRole => "Bạn không có quyền thực hiện thao tác này.",
        BookingBanned => "Tài khoản đang bị tạm khóa quyền đặt chỗ do vắng mặt nhiều lần.",
        ResourceNotFound => "Không tìm thấy dữ liệu yêu cầu.",
        TripFull => "Chuyến xe đã hết chỗ trống.",
        TargetTripFull => "Chuyến muốn đổi sang đã hết chỗ trống.",
        SlotConflict => "Bạn đã có vé khác trong cùng khung giờ và chiều đi.",
        VehicleConflict => "Xe đã được phân cho một chuyến chưa hủy khác trong cùng khung ca và chiều di chuyển.",
        InvalidStateTransition => "Trạng thái hiện tại không cho phép thao tác này.",
        BookingWindowClosed => "Chuyến đã đóng đăng ký.",
        CancellationWindowClosed => "Đã chốt danh sách, không thể hủy vé (trước giờ chạy 12 giờ).",
        ServiceUnavailable => "Dịch vụ tính đường tạm thời không khả dụng, vui lòng thử lại sau.",
        _ => "Đã có lỗi xảy ra, vui lòng thử lại sau.",
    };
}

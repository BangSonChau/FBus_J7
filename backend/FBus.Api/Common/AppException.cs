namespace FBus.Api.Common;

/// <summary>Lỗi nghiệp vụ. Ném ở bất kỳ đâu; ErrorHandlingMiddleware chuyển thành envelope lỗi chuẩn.</summary>
public sealed class AppException(string code, string? message = null, object? details = null)
    : Exception(message ?? ErrorCodes.DefaultMessage(code))
{
    public string Code { get; } = code;
    public object? Details { get; } = details;
    public int StatusCode => ErrorCodes.StatusFor(Code);
}

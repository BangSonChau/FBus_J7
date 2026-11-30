namespace FBus.Api.Common;

/// <summary>Envelope thành công: { success: true, data, message } — docs/05-API-SPEC.md §1.1.</summary>
public sealed record ApiResponse<T>(bool Success, T Data, string Message);

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string message = "OK") => new(true, data, message);
}

/// <summary>Envelope lỗi: { success: false, error: { code, message, details } }.</summary>
public sealed record ApiErrorResponse(bool Success, ApiError Error)
{
    public static ApiErrorResponse From(string code, string? message = null, object? details = null) =>
        new(false, new ApiError(code, message ?? ErrorCodes.DefaultMessage(code), details));
}

public sealed record ApiError(string Code, string Message, object? Details);

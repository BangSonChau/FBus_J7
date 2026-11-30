namespace FBus.Api.Common;

/// <summary>Đổi mọi exception thành envelope lỗi chuẩn; không bao giờ trả stack trace ra client.</summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex) when (!context.Response.HasStarted)
        {
            await WriteAsync(context, ex.StatusCode, ApiErrorResponse.From(ex.Code, ex.Message, ex.Details));
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteAsync(context, StatusCodes.Status500InternalServerError, ApiErrorResponse.From(ErrorCodes.InternalError));
        }
    }

    private static Task WriteAsync(HttpContext context, int status, ApiErrorResponse body)
    {
        context.Response.Clear();
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(body);
    }
}

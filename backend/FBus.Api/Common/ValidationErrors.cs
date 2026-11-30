using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Common;

/// <summary>Lỗi model binding/DataAnnotations của controller ⇒ 400 VALIDATION_ERROR theo envelope chuẩn.</summary>
public static class ValidationErrors
{
    public static IActionResult ToResponse(ActionContext context)
    {
        var details = context.ModelState
            .Where(e => e.Value is { Errors.Count: > 0 })
            .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray());
        return new BadRequestObjectResult(ApiErrorResponse.From(ErrorCodes.ValidationError, details: details));
    }
}

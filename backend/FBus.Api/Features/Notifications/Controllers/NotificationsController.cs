using FBus.Api.Common;
using FBus.Api.Features.Notifications.Dtos;
using FBus.Api.Features.Notifications.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Notifications.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize(Roles = $"{nameof(UserRole.STUDENT)},{nameof(UserRole.COORDINATOR)},{nameof(UserRole.ADMIN)}")]
public sealed class NotificationsController(NotificationService notificationService) : ControllerBase
{
    private readonly NotificationService _notificationService = notificationService;

    [HttpGet("my")]
    [ProducesResponseType(typeof(ApiResponse<NotificationListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<NotificationListResponse>>> GetMine(
        [FromQuery] bool unreadOnly,
        CancellationToken ct)
    {
        var result = await _notificationService.GetMineAsync(User.GetUserId(), unreadOnly, ct);
        return Ok(ApiResponse.Ok(result));
    }

    [HttpPatch("{notificationId:guid}/read")]
    [ProducesResponseType(typeof(ApiResponse<NotificationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<NotificationResponse>>> MarkRead(Guid notificationId, CancellationToken ct)
    {
        var result = await _notificationService.MarkReadAsync(notificationId, User.GetUserId(), ct);
        return Ok(ApiResponse.Ok(result));
    }

    [HttpPost("read-all")]
    [ProducesResponseType(typeof(ApiResponse<ReadAllResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<ReadAllResponse>>> MarkAllRead(CancellationToken ct)
    {
        var result = await _notificationService.MarkAllReadAsync(User.GetUserId(), ct);
        return Ok(ApiResponse.Ok(result));
    }
}

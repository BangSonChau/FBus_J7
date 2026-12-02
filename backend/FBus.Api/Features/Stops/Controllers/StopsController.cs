using FBus.Api.Common;
using FBus.Api.Features.Stops.Dtos;
using FBus.Api.Features.Stops.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Stops.Controllers;

[ApiController]
public sealed class StopsController(StopService stopService) : ControllerBase
{
    private readonly StopService _stopService = stopService;

    [HttpGet("api/v1/stops")]
    [Authorize(Roles = $"{nameof(UserRole.STUDENT)},{nameof(UserRole.COORDINATOR)},{nameof(UserRole.ADMIN)}")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StopResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StopResponse>>>> GetStops(
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var role = User.GetUserRole();
        var stops = await _stopService.GetStopsAsync(includeInactive, role, ct);
        return Ok(ApiResponse.Ok(stops));
    }

    [HttpPost("api/v1/admin/stops")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<StopResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<StopResponse>>> CreateStop(
        [FromBody] CreateStopRequest request,
        CancellationToken ct = default)
    {
        var created = await _stopService.CreateStopAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(created));
    }

    [HttpPatch("api/v1/admin/stops/{stopId}")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<StopResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<StopResponse>>> UpdateStop(
        Guid stopId,
        [FromBody] UpdateStopRequest request,
        CancellationToken ct = default)
    {
        var updated = await _stopService.UpdateStopAsync(stopId, request, ct);
        return Ok(ApiResponse.Ok(updated));
    }
}

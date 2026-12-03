using FBus.Api.Common;
using FBus.Api.Features.Routing.Dtos;
using FBus.Api.Features.Routing.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Routing.Controllers;

[ApiController]
public sealed class RoutingController(RoutingService routingService) : ControllerBase
{
    private readonly RoutingService _routingService = routingService;

    [HttpGet("api/v1/stops/routes")]
    [Authorize(Roles = $"{nameof(UserRole.STUDENT)},{nameof(UserRole.COORDINATOR)},{nameof(UserRole.ADMIN)}")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StopRouteResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StopRouteResponse>>>> GetStopRoutes(CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _routingService.GetAllAsync(ct)));

    [HttpPost("api/v1/admin/stops/{stopId:guid}/route/refresh")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<StopRouteResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiResponse<StopRouteResponse>>> RefreshStopRoute(
        Guid stopId,
        CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _routingService.RefreshStopRouteAsync(stopId, ct)));
}

using FBus.Api.Common;
using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Features.Vehicles.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Vehicles.Controllers;

[ApiController]
[Route("api/v1/admin/vehicles")]
[Authorize(Roles = nameof(UserRole.ADMIN))]
public sealed class VehiclesController(VehicleService vehicleService) : ControllerBase
{
    private readonly VehicleService _vehicleService = vehicleService;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<VehicleResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<VehicleResponse>>>> GetVehicles(
        [FromQuery] VehicleQuery query,
        CancellationToken ct)
    {
        var vehicles = await _vehicleService.GetVehiclesAsync(query, ct);
        return Ok(ApiResponse.Ok(vehicles));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<VehicleResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<VehicleResponse>>> CreateVehicle(
        [FromBody] CreateVehicleRequest request,
        CancellationToken ct)
    {
        var created = await _vehicleService.CreateVehicleAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(created));
    }

    [HttpPatch("{vehicleId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<VehicleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<VehicleResponse>>> UpdateVehicle(
        Guid vehicleId,
        [FromBody] UpdateVehicleRequest request,
        CancellationToken ct)
    {
        var updated = await _vehicleService.UpdateVehicleAsync(vehicleId, request, ct);
        return Ok(ApiResponse.Ok(updated));
    }
}

using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Features.Trips.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Trips.Controllers;

[ApiController]
[Route("api/v1/trips")]
[Authorize(Roles = $"{nameof(UserRole.STUDENT)},{nameof(UserRole.COORDINATOR)},{nameof(UserRole.ADMIN)}")]
public sealed class TripsController(TripService tripService) : ControllerBase
{
    private readonly TripService _tripService = tripService;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TripSummaryResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TripSummaryResponse>>>> SearchTrips(
        [FromQuery] TripSearchQuery query,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var trips = await _tripService.SearchTripsAsync(query, userId, ct);
        return Ok(ApiResponse.Ok(trips));
    }
}

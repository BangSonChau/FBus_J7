using FBus.Api.Common;
using FBus.Api.Features.Trips.Dtos;
using FBus.Api.Features.Trips.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Trips.Controllers;

[ApiController]
public sealed class TripsController(TripService tripService) : ControllerBase
{
    private readonly TripService _tripService = tripService;

    [HttpGet("api/v1/trips")]
    [Authorize(Roles = $"{nameof(UserRole.STUDENT)},{nameof(UserRole.COORDINATOR)},{nameof(UserRole.ADMIN)}")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TripSummaryResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TripSummaryResponse>>>> SearchTrips(
        [FromQuery] TripSearchQuery query,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var includeDraft = query.IncludeDraft && User.GetUserRole() == UserRole.ADMIN;
        var trips = await _tripService.SearchTripsAsync(query, userId, includeDraft, ct);
        return Ok(ApiResponse.Ok(trips));
    }

    [HttpPost("api/v1/admin/trips")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<TripSummaryResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<TripSummaryResponse>>> CreateTrip(
        [FromBody] CreateTripRequest request,
        CancellationToken ct)
    {
        var adminUserId = User.GetUserId();
        var created = await _tripService.CreateTripAsync(request, adminUserId, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(created));
    }

    [HttpPut("api/v1/admin/trips/{tripId:guid}")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<TripSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<TripSummaryResponse>>> UpdateDraftTrip(
        Guid tripId,
        [FromBody] CreateTripRequest request,
        CancellationToken ct)
    {
        var updated = await _tripService.UpdateDraftTripAsync(tripId, request, ct);
        return Ok(ApiResponse.Ok(updated));
    }

    [HttpDelete("api/v1/admin/trips/{tripId:guid}")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteDraftTrip(Guid tripId, CancellationToken ct)
    {
        await _tripService.DeleteDraftTripAsync(tripId, ct);
        return NoContent();
    }

    [HttpPost("api/v1/admin/trips/{tripId:guid}/publish")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<TripSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<TripSummaryResponse>>> PublishTrip(Guid tripId, CancellationToken ct)
    {
        var published = await _tripService.PublishTripAsync(tripId, ct);
        return Ok(ApiResponse.Ok(published));
    }

    [HttpPost("api/v1/admin/trips/publish-day")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<PublishDayResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<PublishDayResponse>>> PublishDay(
        [FromBody] PublishDayRequest request,
        CancellationToken ct)
    {
        var result = await _tripService.PublishDayAsync(request, ct);
        return Ok(ApiResponse.Ok(result));
    }

    [HttpPatch("api/v1/admin/trips/{tripId:guid}")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<TripSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<TripSummaryResponse>>> RescheduleTrip(
        Guid tripId,
        [FromBody] RescheduleTripRequest request,
        CancellationToken ct)
    {
        var updated = await _tripService.RescheduleTripAsync(tripId, request, ct);
        return Ok(ApiResponse.Ok(updated));
    }

    [HttpPatch("api/v1/admin/trips/{tripId:guid}/vehicle")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<TripSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<TripSummaryResponse>>> ChangeTripVehicle(
        Guid tripId,
        [FromBody] ChangeTripVehicleRequest request,
        CancellationToken ct)
    {
        var updated = await _tripService.ChangeTripVehicleAsync(tripId, request, ct);
        return Ok(ApiResponse.Ok(updated));
    }

    [HttpPost("api/v1/admin/trips/{tripId:guid}/cancel")]
    [Authorize(Roles = nameof(UserRole.ADMIN))]
    [ProducesResponseType(typeof(ApiResponse<TripSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<TripSummaryResponse>>> CancelTrip(
        Guid tripId,
        [FromBody] CancelTripRequest request,
        CancellationToken ct)
    {
        var cancelled = await _tripService.CancelTripAsync(tripId, request, ct);
        return Ok(ApiResponse.Ok(cancelled));
    }
}

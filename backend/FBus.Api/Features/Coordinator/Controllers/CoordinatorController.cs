using FBus.Api.Common;
using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Features.Coordinator.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Coordinator.Controllers;

[ApiController]
[Route("api/v1/coordinator/trips")]
[Authorize(Roles = nameof(UserRole.COORDINATOR))]
public sealed class CoordinatorController(CoordinatorService coordinatorService) : ControllerBase
{
    private readonly CoordinatorService _coordinatorService = coordinatorService;

    [HttpGet("{tripId:guid}/roster")]
    [ProducesResponseType(typeof(ApiResponse<RosterResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<RosterResponse>>> GetRoster(Guid tripId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _coordinatorService.GetRosterAsync(tripId, ct)));

    [HttpPost("{tripId:guid}/start-boarding")]
    [ProducesResponseType(typeof(ApiResponse<RosterTripDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<RosterTripDto>>> StartBoarding(Guid tripId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _coordinatorService.StartBoardingAsync(tripId, ct)));

    [HttpPatch("{tripId:guid}/bookings/{bookingId:guid}/attendance")]
    [ProducesResponseType(typeof(ApiResponse<AttendanceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<AttendanceResponse>>> SetAttendance(
        Guid tripId,
        Guid bookingId,
        [FromBody] AttendanceRequest request,
        CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _coordinatorService.SetAttendanceAsync(tripId, bookingId, User.GetUserId(), request, ct)));

    [HttpPost("{tripId:guid}/complete")]
    [ProducesResponseType(typeof(ApiResponse<CompleteTripResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse<CompleteTripResponse>>> CompleteTrip(Guid tripId, CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _coordinatorService.CompleteTripAsync(tripId, User.GetUserId(), ct)));
}

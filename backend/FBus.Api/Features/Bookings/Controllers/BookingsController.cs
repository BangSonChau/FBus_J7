using FBus.Api.Common;
using FBus.Api.Features.Bookings.Dtos;
using FBus.Api.Features.Bookings.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Bookings.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize(Roles = nameof(UserRole.STUDENT))]
public sealed class BookingsController(BookingService bookingService) : ControllerBase
{
    private readonly BookingService _bookingService = bookingService;

    [HttpGet("bookings/my")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<MyBookingResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MyBookingResponse>>>> GetMyBookings(
        [FromQuery] BookingStatusGroup? statusGroup,
        CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var bookings = await _bookingService.GetMyBookingsAsync(studentId, statusGroup, ct);
        return Ok(ApiResponse.Ok(bookings));
    }

    [HttpPost("trips/{tripId:guid}/bookings")]
    [ProducesResponseType(typeof(ApiResponse<CreateBookingResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<CreateBookingResponse>>> CreateBooking(
        Guid tripId,
        [FromBody] CreateBookingRequest request,
        CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var booking = await _bookingService.CreateBookingAsync(tripId, studentId, request, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(booking));
    }

    [HttpPost("bookings/{bookingId:guid}/switch-trip")]
    [ProducesResponseType(typeof(ApiResponse<SwitchTripResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<SwitchTripResponse>>> SwitchTrip(
        Guid bookingId,
        [FromBody] SwitchTripRequest request,
        CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var result = await _bookingService.SwitchTripAsync(bookingId, studentId, request, ct);
        return Ok(ApiResponse.Ok(result));
    }

    [HttpPost("bookings/{bookingId:guid}/cancel")]
    [ProducesResponseType(typeof(ApiResponse<CancelBookingResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ApiResponse<CancelBookingResponse>>> CancelBooking(
        Guid bookingId,
        CancellationToken ct)
    {
        var studentId = User.GetUserId();
        var result = await _bookingService.CancelBookingAsync(bookingId, studentId, ct);
        return Ok(ApiResponse.Ok(result));
    }
}

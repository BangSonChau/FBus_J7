using FBus.Api.Common;
using FBus.Api.Features.Vehicles.Dtos;
using FBus.Api.Features.Vehicles.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Vehicles.Controllers;

[ApiController]
[Route("api/v1/admin/vehicle-suggestions")]
[Authorize(Roles = nameof(UserRole.ADMIN))]
public sealed class VehicleSuggestionsController(VehicleSuggestionService suggestionService) : ControllerBase
{
    private readonly VehicleSuggestionService _suggestionService = suggestionService;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<VehicleSuggestionResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<VehicleSuggestionResponse>>>> GetSuggestions(
        [FromQuery] DateOnly? serviceDate,
        CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _suggestionService.GetSuggestionsAsync(serviceDate, ct)));
}

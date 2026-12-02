using FBus.Api.Common;
using FBus.Api.Features.Violations.Dtos;
using FBus.Api.Features.Violations.Services;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Violations.Controllers;

[ApiController]
[Route("api/v1/admin/students/{studentId:guid}")]
[Authorize(Roles = nameof(UserRole.ADMIN))]
public sealed class ViolationsController(ViolationService violationService) : ControllerBase
{
    private readonly ViolationService _violationService = violationService;

    [HttpGet("violations")]
    [ProducesResponseType(typeof(ApiResponse<StudentViolationsResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<StudentViolationsResponse>>> GetStudentViolations(
        Guid studentId,
        CancellationToken ct)
    {
        var result = await _violationService.GetStudentViolationsAsync(studentId, ct);
        return Ok(ApiResponse.Ok(result));
    }

    [HttpPost("unban")]
    [ProducesResponseType(typeof(ApiResponse<UnbanStudentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<UnbanStudentResponse>>> UnbanStudent(
        Guid studentId,
        [FromBody] UnbanStudentRequest request,
        CancellationToken ct)
    {
        var adminUserId = User.GetUserId();
        var result = await _violationService.UnbanStudentAsync(studentId, adminUserId, request, ct);
        return Ok(ApiResponse.Ok(result));
    }
}

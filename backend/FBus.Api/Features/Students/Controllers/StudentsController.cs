using FBus.Api.Common;
using FBus.Api.Features.Students.Dtos;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Students;

[ApiController]
[Route("api/v1/admin/students")]
[Authorize(Roles = nameof(UserRole.ADMIN))]
public sealed class StudentsController(StudentService studentService) : ControllerBase
{
    private readonly StudentService _studentService = studentService;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StudentSearchItemDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StudentSearchItemDto>>>> Search(
        [FromQuery] string? search,
        CancellationToken ct) =>
        Ok(ApiResponse.Ok(await _studentService.SearchAsync(search, ct)));
}

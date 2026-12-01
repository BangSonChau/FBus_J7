using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Auth.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FBus.Api.Features.Auth.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService authService, IHostEnvironment environment) : ControllerBase
{
    private readonly AuthService _authService = authService;
    private readonly IHostEnvironment _environment = environment;

    [HttpPost("google")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> GoogleLogin(
        [FromBody] GoogleLoginRequest request,
        CancellationToken ct)
    {
        var result = await _authService.LoginWithGoogleAsync(request.IdToken, ct);
        return Ok(ApiResponse.Ok(result));
    }

    [HttpPost("dev-login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> DevLogin(
        [FromBody] DevLoginRequest request,
        CancellationToken ct)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound(ApiErrorResponse.From(ErrorCodes.ResourceNotFound));
        }

        var result = await _authService.DevLoginAsync(request.Email, ct);
        return Ok(ApiResponse.Ok(result));
    }
}

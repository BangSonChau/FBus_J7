using FBus.Api.Common;
using FBus.Api.Features.Auth.Options;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace FBus.Api.Features.Auth.Services;

// Chỉ kiểm chữ ký + audience; luật email đã xác minh nằm ở AuthService (có test).
public sealed class GoogleTokenValidator(IOptions<GoogleAuthOptions> options, ILogger<GoogleTokenValidator> logger)
    : IGoogleTokenValidator
{
    private readonly GoogleAuthOptions _options = options.Value;

    public async Task<GoogleTokenPayload> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ClientId))
        {
            logger.LogWarning("Google:ClientId chưa cấu hình (backend/FBus.Api/.env) — mọi đăng nhập Google sẽ bị 401.");
            throw new AppException(ErrorCodes.Unauthorized);
        }

        if (string.IsNullOrWhiteSpace(idToken))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        GoogleJsonWebSignature.Payload payload;
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [_options.ClientId],
            };
            payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
        }
        catch (InvalidJwtException)
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        return new GoogleTokenPayload(
            payload.Subject ?? string.Empty,
            payload.Email ?? string.Empty,
            payload.Name ?? string.Empty,
            payload.EmailVerified);
    }
}

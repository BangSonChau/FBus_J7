using FBus.Api.Common;
using FBus.Api.Features.Auth.Options;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace FBus.Api.Features.Auth.Services;

public sealed class GoogleTokenValidator(IOptions<GoogleAuthOptions> options) : IGoogleTokenValidator
{
    private readonly GoogleAuthOptions _options = options.Value;

    public async Task<GoogleTokenPayload> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idToken) || string.IsNullOrWhiteSpace(_options.ClientId))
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

        if (!payload.EmailVerified
            || string.IsNullOrWhiteSpace(payload.Subject)
            || string.IsNullOrWhiteSpace(payload.Email))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        return new GoogleTokenPayload(
            payload.Subject,
            payload.Email,
            payload.Name ?? string.Empty,
            payload.EmailVerified);
    }
}

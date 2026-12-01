using FBus.Api.Common;
using FBus.Api.Features.Auth.Services;

namespace FBus.Tests.Features.Auth;

/// <summary>Fake validator dùng trong test — không gọi mạng Google.</summary>
public sealed class FakeGoogleTokenValidator : IGoogleTokenValidator
{
    private readonly Dictionary<string, GoogleTokenPayload> _tokens = new(StringComparer.Ordinal);

    public void Register(string idToken, GoogleTokenPayload payload) => _tokens[idToken] = payload;

    public Task<GoogleTokenPayload> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (!_tokens.TryGetValue(idToken, out var payload))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        return Task.FromResult(payload);
    }
}

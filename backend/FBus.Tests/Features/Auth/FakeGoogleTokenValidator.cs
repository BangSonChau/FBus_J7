using FBus.Api.Common;
using FBus.Api.Features.Auth.Services;

namespace FBus.Tests.Features.Auth;

/// <summary>Fake validator dùng trong test — không gọi mạng Google.</summary>
public sealed class FakeGoogleTokenValidator : IGoogleTokenValidator
{
    private readonly Dictionary<string, GoogleTokenPayload> _tokens = new(StringComparer.Ordinal);
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _waitFor;
    private int _arrived;

    public void Register(string idToken, GoogleTokenPayload payload) => _tokens[idToken] = payload;

    /// <summary>Giữ các lời gọi lại tới khi đủ <paramref name="count"/> request ⇒ chúng chạy tiếp cùng lúc (test tranh chấp).</summary>
    public void HoldUntilConcurrentCalls(int count) => _waitFor = count;

    public async Task<GoogleTokenPayload> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (!_tokens.TryGetValue(idToken, out var payload))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        if (_waitFor > 0)
        {
            if (Interlocked.Increment(ref _arrived) >= _waitFor)
            {
                _gate.TrySetResult();
            }

            await _gate.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        }

        return payload;
    }
}

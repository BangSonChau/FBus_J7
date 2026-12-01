namespace FBus.Api.Features.Auth.Services;

public sealed record GoogleTokenPayload(string Subject, string Email, string FullName, bool EmailVerified);

/// <summary>Tách riêng xác thực Google ID Token để unit/integration test thay bằng fake mà không gọi mạng.</summary>
public interface IGoogleTokenValidator
{
    Task<GoogleTokenPayload> ValidateAsync(string idToken, CancellationToken ct = default);
}

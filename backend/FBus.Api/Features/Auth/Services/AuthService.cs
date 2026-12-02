using FBus.Api.Common;
using FBus.Api.Features.Auth.Dtos;
using FBus.Api.Features.Auth.Repositories;
using FBus.Api.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FBus.Api.Features.Auth.Services;

public sealed class AuthService(
    AuthRepository repository,
    IGoogleTokenValidator googleTokenValidator,
    JwtTokenGenerator jwtTokenGenerator,
    TimeProvider timeProvider)
{
    private const int MaxFullNameLength = 100;

    private readonly AuthRepository _repository = repository;
    private readonly IGoogleTokenValidator _googleTokenValidator = googleTokenValidator;
    private readonly JwtTokenGenerator _jwtTokenGenerator = jwtTokenGenerator;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<AuthResponse> LoginWithGoogleAsync(string idToken, CancellationToken ct = default)
    {
        var payload = await _googleTokenValidator.ValidateAsync(idToken, ct);
        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email) || string.IsNullOrWhiteSpace(payload.Subject))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        var normalizedEmail = payload.Email.Trim().ToLowerInvariant();
        var user = await _repository.FindByGoogleSubjectOrEmailAsync(payload.Subject, normalizedEmail, ct);

        if (user is null)
        {
            user = new User
            {
                Id = Guid.NewGuid(),
                GoogleSubject = payload.Subject,
                Email = normalizedEmail,
                FullName = NormalizeFullName(payload.FullName, normalizedEmail),
                Role = UserRole.STUDENT,
                CreatedAt = _timeProvider.GetUtcNow().ToUniversalTime(),
            };
            _repository.AddUser(user);
            try
            {
                await _repository.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Hai request đăng nhập lần đầu chạy song song (bấm đúp, 2 tab) ⇒ request kia đã tạo user, dùng lại.
                _repository.Detach(user);
                user = await _repository.FindByGoogleSubjectOrEmailAsync(payload.Subject, normalizedEmail, ct)
                    ?? throw new AppException(ErrorCodes.Unauthorized);
            }
        }
        else if (user.GoogleSubject is null)
        {
            // Tài khoản ADMIN/COORDINATOR (hoặc mẫu) đã seed trước theo email ⇒ liên kết google_subject, giữ nguyên role (BR-26).
            user.GoogleSubject = payload.Subject;
            if (!string.IsNullOrWhiteSpace(payload.FullName))
            {
                user.FullName = NormalizeFullName(payload.FullName, normalizedEmail);
            }

            await _repository.SaveChangesAsync(ct);
        }

        return BuildAuthResponse(user);
    }

    public async Task<AuthResponse> DevLoginAsync(string email, CancellationToken ct = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _repository.FindByEmailAsync(normalizedEmail, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound);

        return BuildAuthResponse(user);
    }

    private AuthResponse BuildAuthResponse(User user)
    {
        var (accessToken, expiresAt) = _jwtTokenGenerator.Generate(user);
        var dto = new AuthUserDto(user.Id, user.FullName, user.Email, user.Role);
        return new AuthResponse(accessToken, expiresAt, dto);
    }

    private static string NormalizeFullName(string rawName, string fallbackEmail)
    {
        var trimmed = string.IsNullOrWhiteSpace(rawName) ? fallbackEmail : rawName.Trim();
        return trimmed.Length <= MaxFullNameLength ? trimmed : trimmed[..MaxFullNameLength];
    }
}

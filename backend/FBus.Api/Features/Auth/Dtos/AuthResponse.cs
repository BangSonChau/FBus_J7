using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Auth.Dtos;

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, AuthUserDto User);

public sealed record AuthUserDto(Guid Id, string FullName, string Email, UserRole Role);

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FBus.Api.Features.Auth.Options;
using FBus.Api.Infrastructure.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FBus.Api.Common;

public static class AuthExtensions
{
    private const int MinimumSigningKeyLength = 32;

    public static IServiceCollection AddFBusAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<GoogleAuthOptions>(configuration.GetSection(GoogleAuthOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        var initialJwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(initialJwt.SigningKey) || initialJwt.SigningKey.Length < MinimumSigningKeyLength)
        {
            throw new InvalidOperationException(
                $"Missing or too short 'Jwt:SigningKey' (must be at least {MinimumSigningKeyLength} characters).");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((options, jwtOptionsAccessor, timeProvider) =>
            {
                var jwtOptions = jwtOptionsAccessor.Value;
                var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));

                options.MapInboundClaims = false;
                options.TimeProvider = timeProvider;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role",
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = timeProvider.GetUtcNow().UtcDateTime;
                        if (notBefore.HasValue && now < notBefore.Value)
                        {
                            return false;
                        }

                        return expires.HasValue && now < expires.Value;
                    },
                };

                options.Events = new JwtBearerEvents
                {
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        if (context.Response.HasStarted)
                        {
                            return Task.CompletedTask;
                        }

                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return context.Response.WriteAsJsonAsync(ApiErrorResponse.From(ErrorCodes.Unauthorized));
                    },
                    OnForbidden = context =>
                    {
                        if (context.Response.HasStarted)
                        {
                            return Task.CompletedTask;
                        }

                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return context.Response.WriteAsJsonAsync(ApiErrorResponse.From(ErrorCodes.ForbiddenRole));
                    },
                };
            });

        // Mọi endpoint ngoài [AllowAnonymous] mặc định yêu cầu Bearer JWT hợp lệ (BR-25).
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());

        return services;
    }

    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(raw, out var userId))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        return userId;
    }

    public static UserRole GetUserRole(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue("role");
        if (!Enum.TryParse<UserRole>(raw, ignoreCase: false, out var role))
        {
            throw new AppException(ErrorCodes.Unauthorized);
        }

        return role;
    }
}

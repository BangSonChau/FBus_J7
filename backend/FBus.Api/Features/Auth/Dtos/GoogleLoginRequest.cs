using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Auth.Dtos;

public sealed record GoogleLoginRequest([property: Required] string IdToken);

using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Auth.Dtos;

public sealed record DevLoginRequest([property: Required, EmailAddress] string Email);

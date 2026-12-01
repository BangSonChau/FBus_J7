using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Auth.Dtos;

public sealed record DevLoginRequest([Required, EmailAddress] string Email);

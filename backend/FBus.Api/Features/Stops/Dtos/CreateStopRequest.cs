using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Stops.Dtos;

public sealed record CreateStopRequest(
    [Required, MaxLength(30)] string Code,
    [Required, MaxLength(150)] string Name,
    [MaxLength(255)] string? Address = null,
    bool IsCampus = false,
    double? Latitude = null,
    double? Longitude = null);

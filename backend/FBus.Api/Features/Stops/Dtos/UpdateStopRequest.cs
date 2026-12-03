using System.ComponentModel.DataAnnotations;

namespace FBus.Api.Features.Stops.Dtos;

public sealed record UpdateStopRequest(
    [MaxLength(150)] string? Name = null,
    [MaxLength(255)] string? Address = null,
    bool? IsActive = null,
    double? Latitude = null,
    double? Longitude = null);

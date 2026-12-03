using System.ComponentModel.DataAnnotations;
using FBus.Api.Common;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Coordinator.Dtos;

/// <summary>Bộ đếm đối chiếu (BR-19). confirmedCount = số vé đang chiếm ghế (CONFIRMED + BOARDED + NO_SHOW).</summary>
public sealed record TripCountsDto(int ConfirmedCount, int BoardedCount, int NoShowCount, int WaitlistCount);

public sealed record RosterTripDto(
    Guid Id,
    string TripCode,
    TripStatus Status,
    int Capacity,
    int ConfirmedCount,
    int BoardedCount,
    int NoShowCount,
    int WaitlistCount,
    TripVehicleDto? Vehicle = null);

public sealed record RosterTicketDto(
    Guid BookingId,
    Guid StudentId,
    string? StudentCode,
    string FullName,
    BookingStatus Status,
    DateTimeOffset? BoardedAt);

public sealed record RosterWaitlistDto(
    Guid BookingId,
    Guid StudentId,
    string? StudentCode,
    string FullName,
    int QueueSeq,
    int WaitlistPosition,
    BookingStatus Status);

public sealed record RosterResponse(
    RosterTripDto Trip,
    IReadOnlyList<RosterTicketDto> ConfirmedList,
    IReadOnlyList<RosterWaitlistDto> Waitlist);

public sealed record AttendanceRequest
{
    [Required(ErrorMessage = "Thiếu trạng thái điểm danh (status).")]
    public BookingStatus? Status { get; init; }
}

public sealed record AttendanceResponse(
    Guid BookingId,
    BookingStatus Status,
    DateTimeOffset? BoardedAt,
    Guid? CheckedBy,
    int BoardedCount,
    int ConfirmedCount,
    int NoShowCount,
    int Capacity);

public sealed record CompleteTripResponse(
    Guid TripId,
    TripStatus Status,
    int BoardedCount,
    int NoShowCount,
    int Capacity);

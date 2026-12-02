using FBus.Api.Common;
using FBus.Api.Features.Coordinator.Dtos;
using FBus.Api.Features.Coordinator.Repositories;
using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Coordinator.Services;

public sealed class CoordinatorService(CoordinatorRepository repository, TimeProvider timeProvider)
{
    private const int ViolationWindowDays = 30;
    private const int MaxNoShowThreshold = 3;
    private const int BanDurationDays = 7;

    private readonly CoordinatorRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<RosterResponse> GetRosterAsync(Guid tripId, CancellationToken ct = default) =>
        await _repository.GetRosterAsync(tripId, ct)
        ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe.");

    public async Task<RosterTripDto> StartBoardingAsync(Guid tripId, CancellationToken ct = default)
    {
        var result = await _repository.TryStartBoardingAsync(tripId, _timeProvider.GetUtcNow(), ct);
        return result.Outcome switch
        {
            CoordinatorOutcome.Ok => result.Trip!,
            CoordinatorOutcome.NotFound => throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe."),
            _ => throw new AppException(
                ErrorCodes.InvalidStateTransition, "Chỉ bắt đầu đón khách được với chuyến đã chốt danh sách (LOCKED)."),
        };
    }

    public async Task<AttendanceResponse> SetAttendanceAsync(
        Guid tripId,
        Guid bookingId,
        Guid coordinatorId,
        AttendanceRequest request,
        CancellationToken ct = default)
    {
        if (request.Status is not (BookingStatus.BOARDED or BookingStatus.NO_SHOW or BookingStatus.CONFIRMED))
        {
            throw new AppException(
                ErrorCodes.ValidationError,
                "Trạng thái điểm danh chỉ nhận BOARDED, NO_SHOW hoặc CONFIRMED (hoàn tác).",
                new { field = "status" });
        }

        var result = await _repository.TrySetAttendanceAsync(
            tripId, bookingId, request.Status.Value, coordinatorId, _timeProvider.GetUtcNow(), ct);

        return result.Outcome switch
        {
            CoordinatorOutcome.Ok => result.Response!,
            CoordinatorOutcome.NotFound => throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến hoặc vé trên chuyến này."),
            _ => throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Chỉ điểm danh được khi chuyến đang đón khách (BOARDING) và vé đang CONFIRMED, BOARDED hoặc NO_SHOW."),
        };
    }

    public async Task<CompleteTripResponse> CompleteTripAsync(
        Guid tripId,
        Guid coordinatorId,
        CancellationToken ct = default)
    {
        var now = _timeProvider.GetUtcNow().ToUniversalTime();
        var result = await _repository.TryCompleteTripAsync(
            tripId,
            coordinatorId,
            now,
            ViolationWindowDays,
            MaxNoShowThreshold,
            BanDurationDays,
            ct);

        return result.Outcome switch
        {
            CoordinatorOutcome.Ok => result.Response!,
            CoordinatorOutcome.NotFound => throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy chuyến xe."),
            _ => throw new AppException(
                ErrorCodes.InvalidStateTransition,
                "Chỉ hoàn tất được chuyến đang ở trạng thái đón khách (BOARDING)."),
        };
    }
}

using FBus.Api.Common;
using FBus.Api.Features.Notifications.Dtos;
using FBus.Api.Features.Notifications.Repositories;

namespace FBus.Api.Features.Notifications.Services;

public sealed class NotificationService(NotificationRepository repository)
{
    private readonly NotificationRepository _repository = repository;

    public Task<NotificationListResponse> GetMineAsync(Guid userId, bool unreadOnly, CancellationToken ct = default) =>
        _repository.GetMineAsync(userId, unreadOnly, ct);

    public async Task<NotificationResponse> MarkReadAsync(Guid notificationId, Guid userId, CancellationToken ct = default)
    {
        var notification = await _repository.FindAsync(notificationId, ct)
            ?? throw new AppException(ErrorCodes.ResourceNotFound, "Không tìm thấy thông báo.");

        // BR-24: mỗi thông báo thuộc duy nhất 1 người nhận.
        if (notification.UserId != userId)
        {
            throw new AppException(ErrorCodes.ForbiddenRole, "Bạn không có quyền thao tác thông báo của người khác.");
        }

        await _repository.MarkReadAsync(notificationId, ct);
        return NotificationRepository.ToResponse(notification) with { IsRead = true };
    }

    public async Task<ReadAllResponse> MarkAllReadAsync(Guid userId, CancellationToken ct = default)
    {
        await _repository.MarkAllReadAsync(userId, ct);
        return new ReadAllResponse(0);
    }
}

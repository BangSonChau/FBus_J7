using FBus.Api.Infrastructure.Entities;

namespace FBus.Api.Features.Notifications.Dtos;

public sealed record NotificationResponse(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    Guid? RelatedTripId,
    Guid? RelatedBookingId,
    bool IsRead,
    DateTimeOffset CreatedAt);

public sealed record NotificationListResponse(int UnreadCount, IReadOnlyList<NotificationResponse> Items);

public sealed record ReadAllResponse(int UnreadCount);

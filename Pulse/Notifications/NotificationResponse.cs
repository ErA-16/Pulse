namespace Pulse.Notifications;

public sealed record NotificationResponse(
    Guid Id,
    string Title,
    string Body,
    Guid? OrderId,
    Guid? OfferId,
    bool IsRead,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);

public sealed record NotificationPageResponse(
    IReadOnlyList<NotificationResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    int UnreadCount);

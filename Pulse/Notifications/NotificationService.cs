using System.Data;
using Microsoft.EntityFrameworkCore;
using Pulse.Common;
using Pulse.Data;

namespace Pulse.Notifications;

public sealed class NotificationService(AppDbContext db, TimeProvider timeProvider)
{
    public async Task<NotificationPageResponse> GetPageAsync(
        NotificationRecipientType recipientType,
        Guid recipientId,
        int page,
        int pageSize,
        bool unreadOnly,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var query = db.Notifications.AsNoTracking()
            .Where(n => n.RecipientType == recipientType && n.RecipientId == recipientId);

        var unreadCount = await query.CountAsync(n => n.ReadAt == null, cancellationToken);

        if (unreadOnly)
        {
            query = query.Where(n => n.ReadAt == null);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var skip = (long)(page - 1) * pageSize;
        List<NotificationResponse> items = [];

        if (skip <= int.MaxValue)
        {
            items = await query
                .OrderByDescending(n => n.CreatedAt)
                .ThenByDescending(n => n.Id)
                .Skip((int)skip)
                .Take(pageSize)
                .Select(n => new NotificationResponse(
                    n.Id,
                    n.Title,
                    n.Body,
                    n.OrderId,
                    n.OfferId,
                    n.ReadAt != null,
                    n.CreatedAt,
                    n.ReadAt))
                .ToListAsync(cancellationToken);
        }

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        var response = new NotificationPageResponse(
            items,
            page,
            pageSize,
            totalCount,
            totalPages,
            unreadCount);

        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task MarkReadAsync(
        NotificationRecipientType recipientType,
        Guid recipientId,
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        var notification = await db.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId
                && n.RecipientType == recipientType
                && n.RecipientId == recipientId, cancellationToken)
            ?? throw new NotFoundException("NOTIFICATION_NOT_FOUND", "The notification was not found.");

        if (notification.ReadAt is not null)
        {
            return;
        }

        notification.ReadAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAllReadAsync(
        NotificationRecipientType recipientType,
        Guid recipientId,
        CancellationToken cancellationToken)
    {
        var readAt = timeProvider.GetUtcNow();

        await db.Notifications
            .Where(n => n.RecipientType == recipientType
                && n.RecipientId == recipientId
                && n.ReadAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAt, readAt), cancellationToken);
    }
}

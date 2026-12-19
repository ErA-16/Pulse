using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pulse.Data;
using Pulse.Orders;

namespace Pulse.Notifications;

public sealed class NotificationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<NotificationSettings> notificationOptions,
    IOptions<EmailSettings> emailOptions,
    TimeProvider timeProvider,
    ILogger<NotificationWorker> logger) : BackgroundService
{
    private sealed record NotificationDraft(
        NotificationRecipientType RecipientType,
        Guid RecipientId,
        Guid? OrderId,
        Guid? OfferId,
        string Title,
        string Body,
        string? EmailAddress,
        bool EmailEligible);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = notificationOptions.Value;

        if (!settings.Enabled)
        {
            logger.LogInformation("Notification worker is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(settings.PollIntervalSeconds),
            timeProvider);

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunOnceAsync(stoppingToken);

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    return;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sender = scope.ServiceProvider.GetRequiredService<ResendEmailSender>();
            var settings = notificationOptions.Value;
            var email = emailOptions.Value;

            await CreateNotificationsAsync(db, settings, email, cancellationToken);
            await SendEmailsAsync(db, sender, email, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Notification cycle failed.");
        }
    }

    private async Task CreateNotificationsAsync(
        AppDbContext db,
        NotificationSettings settings,
        EmailSettings emailSettings,
        CancellationToken cancellationToken)
    {
        var messageIds = await db.OutboxMessages.AsNoTracking()
            .Where(m => m.NotifiedAt == null)
            .OrderBy(m => m.OccurredAt)
            .ThenBy(m => m.Id)
            .Take(settings.BatchSize)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

        foreach (var messageId in messageIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                var message = await db.OutboxMessages
                    .FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);

                if (message is null || message.NotifiedAt is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    continue;
                }

                var utcNow = timeProvider.GetUtcNow();
                var drafts = await BuildDraftsAsync(db, message, cancellationToken);

                if (drafts.Count == 0)
                {
                    logger.LogDebug(
                        "No notification drafts were created for outbox event {EventName} ({MessageId}).",
                        message.EventName,
                        message.Id);
                }
                else
                {
                    logger.LogInformation(
                        "Created {Count} notifications for outbox event {EventName} ({MessageId}).",
                        drafts.Count,
                        message.EventName,
                        message.Id);
                }

                foreach (var draft in drafts)
                {
                    db.Notifications.Add(ToNotification(draft, message, utcNow, emailSettings.Enabled));
                }

                message.NotifiedAt = utcNow;
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                db.ChangeTracker.Clear();
            }
            catch (JsonException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Outbox message {MessageId} has invalid JSON; marking it notified.", messageId);
                await MarkNotifiedAsync(db, messageId, cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            {
                SqlState: "23505",
                ConstraintName: AppDbContext.NotificationSourceRecipientIndexName
            })
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                await MarkNotifiedAsync(db, messageId, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Could not create notifications for outbox message {MessageId}.", messageId);
            }
        }
    }

    private async Task MarkNotifiedAsync(
        AppDbContext db,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow();

        await db.OutboxMessages
            .Where(m => m.Id == messageId && m.NotifiedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.NotifiedAt, utcNow), cancellationToken);

        db.ChangeTracker.Clear();
    }

    private async Task<List<NotificationDraft>> BuildDraftsAsync(
        AppDbContext db,
        OutboxMessage message,
        CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(message.Payload);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var orderId = GetGuid(root, "OrderId");
        var riderId = GetGuid(root, "RiderId");
        var drafts = new List<NotificationDraft>();

        if (riderId is not null)
        {
            switch (message.EventName)
            {
                case "rider.approved":
                {
                    drafts.Add(await CreateRiderDraftAsync(
                        db,
                        riderId.Value,
                        "Rider approved",
                        "Your rider account has been approved.",
                        true,
                        cancellationToken));
                    break;
                }
                case "rider.rejected":
                {
                    var reason = GetString(root, "Reason");
                    var body = string.IsNullOrWhiteSpace(reason)
                        ? "Your rider account was rejected."
                        : $"Your rider account was rejected: {reason}.";

                    drafts.Add(await CreateRiderDraftAsync(
                        db,
                        riderId.Value,
                        "Rider rejected",
                        body,
                        true,
                        cancellationToken));
                    break;
                }
            }
        }

        if (orderId is null)
        {
            return drafts;
        }

        switch (message.EventName)
        {
            case "order.accepted":
            {
                var hospitalId = GetGuid(root, "HospitalId");

                if (hospitalId is not null)
                {
                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Order accepted",
                        $"Order {orderId} was accepted by a rider.",
                        true,
                        cancellationToken));
                }

                break;
            }
            case "order.picked_up":
            {
                var hospitalId = GetGuid(root, "HospitalId");

                if (hospitalId is not null)
                {
                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Order picked up",
                        $"Order {orderId} was picked up.",
                        true,
                        cancellationToken));
                }

                break;
            }
            case "order.in_transit":
            {
                var hospitalId = GetGuid(root, "HospitalId");

                if (hospitalId is not null)
                {
                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Order in transit",
                        $"Order {orderId} is on the way.",
                        false,
                        cancellationToken));
                }

                break;
            }
            case "order.delivered":
            {
                var hospitalId = GetGuid(root, "HospitalId");

                if (hospitalId is not null)
                {
                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Order delivered",
                        $"Order {orderId} was delivered.",
                        true,
                        cancellationToken));
                }

                break;
            }
            case "order.delivery_failed":
            {
                var hospitalId = GetGuid(root, "HospitalId");
                var reason = GetString(root, "Reason");

                if (hospitalId is not null)
                {
                    var body = string.IsNullOrWhiteSpace(reason)
                        ? $"Delivery failed for order {orderId}."
                        : $"Delivery failed for order {orderId}: {reason}.";

                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Delivery failed",
                        body,
                        true,
                        cancellationToken));
                }

                break;
            }
            case "order.sample_flagged":
            {
                var hospitalId = GetGuid(root, "HospitalId");
                var temperatureC = GetDecimal(root, "TemperatureC");

                if (hospitalId is not null)
                {
                    var body = temperatureC is not null
                        ? $"Order {orderId} has a temperature excursion of {temperatureC.Value:0.0} °C."
                        : $"Order {orderId} has a temperature excursion.";

                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Sample temperature alert",
                        body,
                        false,
                        cancellationToken));
                }

                break;
            }
            case "sample.rejected":
            {
                var reason = GetString(root, "Reason");
                var assignedRiderId = await db.Orders.AsNoTracking()
                    .Where(o => o.Id == orderId)
                    .Select(o => o.AssignedRiderId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (assignedRiderId is not null)
                {
                    var body = string.IsNullOrWhiteSpace(reason)
                        ? $"The hospital rejected the sample for order {orderId}."
                        : $"The hospital rejected the sample for order {orderId}: {reason}.";

                    drafts.Add(new NotificationDraft(
                        NotificationRecipientType.Rider,
                        assignedRiderId.Value,
                        orderId.Value,
                        null,
                        "Sample rejected",
                        body,
                        null,
                        false));
                }

                break;
            }
            case "order.cancel_requested":
            {
                var hospitalId = GetGuid(root, "HospitalId");

                if (hospitalId is not null)
                {
                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Cancellation requested",
                        $"Order {orderId} was cancelled after pickup. The rider is returning it.",
                        false,
                        cancellationToken));
                }

                var assignedRiderId = await db.Orders.AsNoTracking()
                    .Where(o => o.Id == orderId)
                    .Select(o => o.AssignedRiderId)
                    .FirstOrDefaultAsync(cancellationToken);

                if (assignedRiderId is not null)
                {
                    drafts.Add(new NotificationDraft(
                        NotificationRecipientType.Rider,
                        assignedRiderId.Value,
                        orderId.Value,
                        null,
                        "Cancellation requested",
                        $"Order {orderId} was cancelled. Return it to the hospital.",
                        null,
                        false));
                }

                break;
            }
            case "order.cancelled":
            {
                var hospitalId = GetGuid(root, "HospitalId");

                if (hospitalId is not null)
                {
                    drafts.Add(await CreateHospitalDraftAsync(
                        db,
                        hospitalId.Value,
                        orderId.Value,
                        null,
                        "Order cancelled",
                        $"Order {orderId} was cancelled.",
                        true,
                        cancellationToken));
                }

                break;
            }
            case "offer.created":
            {
                var offerId = GetGuid(root, "OfferId");

                if (riderId is not null)
                {
                    drafts.Add(new NotificationDraft(
                        NotificationRecipientType.Rider,
                        riderId.Value,
                        orderId.Value,
                        offerId,
                        "New delivery offer",
                        $"Order {orderId} is available. Open the app to accept it.",
                        null,
                        false));
                }

                break;
            }
            default:
                logger.LogDebug("No notification mapping for event {EventName}.", message.EventName);
                break;
        }

        return drafts;
    }

    private static async Task<NotificationDraft> CreateHospitalDraftAsync(
        AppDbContext db,
        Guid hospitalId,
        Guid orderId,
        Guid? offerId,
        string title,
        string body,
        bool emailEligible,
        CancellationToken cancellationToken)
    {
        var emailAddress = await db.Hospitals.AsNoTracking()
            .Where(h => h.Id == hospitalId)
            .Select(h => h.OwnerEmail)
            .FirstOrDefaultAsync(cancellationToken);

        return new NotificationDraft(
            NotificationRecipientType.Hospital,
            hospitalId,
            orderId,
            offerId,
            title,
            body,
            emailAddress,
            emailEligible);
    }

    private static async Task<NotificationDraft> CreateRiderDraftAsync(
        AppDbContext db,
        Guid riderId,
        string title,
        string body,
        bool emailEligible,
        CancellationToken cancellationToken)
    {
        var emailAddress = await db.Riders.AsNoTracking()
            .Where(r => r.Id == riderId)
            .Select(r => r.Email)
            .FirstOrDefaultAsync(cancellationToken);

        return new NotificationDraft(
            NotificationRecipientType.Rider,
            riderId,
            null,
            null,
            title,
            body,
            emailAddress,
            emailEligible);
    }

    private static Notification ToNotification(
        NotificationDraft draft,
        OutboxMessage message,
        DateTimeOffset utcNow,
        bool emailEnabled)
    {
        var emailPending = emailEnabled
            && draft.EmailEligible
            && !string.IsNullOrWhiteSpace(draft.EmailAddress);

        return new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = message.Id,
            RecipientType = draft.RecipientType,
            RecipientId = draft.RecipientId,
            OrderId = draft.OrderId,
            OfferId = draft.OfferId,
            Title = draft.Title,
            Body = draft.Body,
            CreatedAt = utcNow,
            EmailAddress = emailPending ? draft.EmailAddress : null,
            EmailStatus = emailPending ? NotificationEmailStatus.Pending : NotificationEmailStatus.NotRequired,
            EmailAttempts = 0,
            EmailNextAttemptAt = emailPending ? utcNow : null
        };
    }

    private async Task SendEmailsAsync(
        AppDbContext db,
        ResendEmailSender sender,
        EmailSettings settings,
        CancellationToken cancellationToken)
    {
        if (!settings.Enabled)
        {
            return;
        }

        var utcNow = timeProvider.GetUtcNow();
        var notificationIds = await db.Notifications.AsNoTracking()
            .Where(n => n.EmailStatus == NotificationEmailStatus.Pending
                && n.EmailNextAttemptAt != null
                && n.EmailNextAttemptAt <= utcNow)
            .OrderBy(n => n.EmailNextAttemptAt)
            .ThenBy(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Take(settings.BatchSize)
            .Select(n => n.Id)
            .ToListAsync(cancellationToken);

        foreach (var notificationId in notificationIds)
        {
            var notification = await db.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

            if (notification is null || notification.EmailStatus != NotificationEmailStatus.Pending)
            {
                db.ChangeTracker.Clear();
                continue;
            }

            try
            {
                await sender.SendAsync(notification, cancellationToken);

                notification.EmailStatus = NotificationEmailStatus.Sent;
                notification.EmailSentAt = timeProvider.GetUtcNow();
                notification.EmailNextAttemptAt = null;
                notification.EmailLastError = null;
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                logger.LogWarning(ex, "Could not send email for notification {NotificationId}.", notificationId);
                await RecordEmailFailureAsync(db, notificationId, ex, settings, cancellationToken);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task RecordEmailFailureAsync(
        AppDbContext db,
        Guid notificationId,
        Exception exception,
        EmailSettings settings,
        CancellationToken cancellationToken)
    {
        var notification = await db.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

        if (notification is null || notification.EmailStatus != NotificationEmailStatus.Pending)
        {
            return;
        }

        notification.EmailAttempts++;
        notification.EmailLastError = Truncate(exception.Message, 512);

        if (notification.EmailAttempts >= settings.MaxAttempts)
        {
            notification.EmailStatus = NotificationEmailStatus.Failed;
            notification.EmailNextAttemptAt = null;
        }
        else
        {
            var retrySeconds = Math.Min(
                3600,
                settings.RetryDelaySeconds * Math.Pow(2, notification.EmailAttempts - 1));
            notification.EmailNextAttemptAt = timeProvider.GetUtcNow().AddSeconds(retrySeconds);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static Guid? GetGuid(JsonElement root, string propertyName)
    {
        if (root.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
            && Guid.TryParse(value.GetString(), out var id))
        {
            return id;
        }

        return null;
    }

    private static string? GetString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static decimal? GetDecimal(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var number)
            ? number
            : null;
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}

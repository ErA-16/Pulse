namespace Pulse.Notifications;

public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid SourceOutboxMessageId { get; set; }
    public NotificationRecipientType RecipientType { get; set; }
    public Guid RecipientId { get; set; }
    public Guid? OrderId { get; set; }
    public Guid? OfferId { get; set; }
    public string Title { get; set; } = null!;
    public string Body { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public string? EmailAddress { get; set; }
    public NotificationEmailStatus EmailStatus { get; set; }
    public int EmailAttempts { get; set; }
    public DateTimeOffset? EmailNextAttemptAt { get; set; }
    public DateTimeOffset? EmailSentAt { get; set; }
    public string? EmailLastError { get; set; }
}

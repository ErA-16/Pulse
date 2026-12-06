namespace Pulse.Orders;

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string EventName { get; set; } = null!;
    public string Payload { get; set; } = null!;
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? NotifiedAt { get; set; }
}

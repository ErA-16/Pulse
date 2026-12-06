namespace Pulse.Orders;

public sealed class TemperatureReading
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid RiderId { get; set; }
    public decimal TemperatureC { get; set; }
    public bool IsFlagged { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public string ReadingId { get; set; } = null!;
}

namespace Pulse.Orders;

public sealed class OrderEvent
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public string Actor { get; set; } = null!;
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public decimal? Fee { get; set; }
    public int? RuleVersion { get; set; }
    public string? Reason { get; set; }
}

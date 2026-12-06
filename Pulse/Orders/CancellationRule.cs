namespace Pulse.Orders;

public sealed class CancellationRule
{
    public int Version { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public decimal CancellationFeePercentBeforePickup { get; set; }
    public decimal CancellationMinimumFeeNgn { get; set; }
    public decimal CancellationFeePercentAfterPickup { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string CreatedBy { get; set; } = null!;
    public string? Notes { get; set; }
}

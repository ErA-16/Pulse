using Pulse.Orders;

namespace Pulse.Dispatch;

public sealed class Offer
{
    public Guid Id { get; set; }
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public Guid RiderId { get; set; }
    public OfferStatus Status { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
    public uint Version { get; set; }
}

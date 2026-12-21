using Pulse.Dispatch;

namespace Pulse.Orders;

public sealed class Order
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public Guid PickupSiteId { get; set; }
    public Site PickupSite { get; set; } = null!;
    public Guid DropoffSiteId { get; set; }
    public Site DropoffSite { get; set; } = null!;
    public Priority Priority { get; set; }
    public SampleType SampleType { get; set; }
    public OrderStatus Status { get; set; }
    public decimal Price { get; set; }
    public DateTimeOffset DeadlineAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? PickedUpAt { get; set; }
    public DateTimeOffset? InTransitAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid? AssignedRiderId { get; set; }
    public Rider? AssignedRider { get; set; }
    public DateTimeOffset? LastDispatchAttemptAt { get; set; }
    public string IdempotencyKey { get; set; } = null!;
    public int? PricingRuleVersion { get; set; }
    public decimal? LatestTemperatureC { get; set; }
    public bool IsFlagged { get; set; }
    public DateTimeOffset? FlaggedAt { get; set; }
    public SampleDecision SampleDecision { get; set; }
    public DateTimeOffset? SampleDecisionAt { get; set; }
    public string? SampleDecisionReason { get; set; }
    public uint Version { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

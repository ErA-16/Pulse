using Pulse.Orders;

namespace Pulse.Dispatch;

public sealed record OfferResponse(
    Guid Id,
    Guid OrderId,
    OfferStatus Status,
    OrderStatus OrderStatus,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RespondedAt,
    OfferOrderSummary Order);

public sealed record OfferOrderSummary(
    Priority Priority,
    SampleType SampleType,
    SiteSummary PickupSite,
    SiteSummary DropoffSite,
    decimal Price,
    DateTimeOffset DeadlineAt);

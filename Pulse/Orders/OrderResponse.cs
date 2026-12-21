using System.Linq.Expressions;

namespace Pulse.Orders;

public sealed record OrderResponse(
    Guid Id,
    OrderStatus Status,
    Priority Priority,
    SampleType SampleType,
    SiteSummary PickupSite,
    SiteSummary DropoffSite,
    decimal Price,
    DateTimeOffset DeadlineAt,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? InTransitAt,
    DateTimeOffset? CompletedAt,
    Guid? AssignedRiderId,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? RiderPhoneNumber = null,
    string? RiderDisplayName = null,
    decimal? LatestTemperatureC = null,
    bool IsFlagged = false,
    DateTimeOffset? FlaggedAt = null,
    SampleDecision SampleDecision = SampleDecision.Pending,
    DateTimeOffset? SampleDecisionAt = null,
    string? SampleDecisionReason = null)
{
    public static Expression<Func<Order, OrderResponse>> Projection { get; } = o => new OrderResponse(
        o.Id,
        o.Status,
        o.Priority,
        o.SampleType,
        new SiteSummary(
            o.PickupSite.Id,
            o.PickupSite.Name,
            o.PickupSite.Type,
            o.PickupSite.Address,
            o.PickupSite.Latitude,
            o.PickupSite.Longitude),
        new SiteSummary(
            o.DropoffSite.Id,
            o.DropoffSite.Name,
            o.DropoffSite.Type,
            o.DropoffSite.Address,
            o.DropoffSite.Latitude,
            o.DropoffSite.Longitude),
        o.Price,
        o.DeadlineAt,
        o.AcceptedAt,
        o.PickedUpAt,
        o.InTransitAt,
        o.CompletedAt,
        o.AssignedRiderId,
        o.Version,
        o.CreatedAt,
        o.UpdatedAt,
        o.AssignedRiderId != null
            && o.PickedUpAt != null
            && (o.Status == OrderStatus.PickedUp
                || o.Status == OrderStatus.InTransit
                || o.Status == OrderStatus.DeliveryFailed
                || o.Status == OrderStatus.CancelRequested
                || o.Status == OrderStatus.SlaBreached)
                ? o.AssignedRider!.PhoneNumber
                : null,
        o.AssignedRiderId != null && o.AssignedRider != null ? o.AssignedRider.DisplayName : null,
        o.LatestTemperatureC,
        o.IsFlagged,
        o.FlaggedAt,
        o.SampleDecision,
        o.SampleDecisionAt,
        o.SampleDecisionReason);

    public static OrderResponse From(Order order) => new(
        order.Id,
        order.Status,
        order.Priority,
        order.SampleType,
        new SiteSummary(
            order.PickupSite.Id,
            order.PickupSite.Name,
            order.PickupSite.Type,
            order.PickupSite.Address,
            order.PickupSite.Latitude,
            order.PickupSite.Longitude),
        new SiteSummary(
            order.DropoffSite.Id,
            order.DropoffSite.Name,
            order.DropoffSite.Type,
            order.DropoffSite.Address,
            order.DropoffSite.Latitude,
            order.DropoffSite.Longitude),
        order.Price,
        order.DeadlineAt,
        order.AcceptedAt,
        order.PickedUpAt,
        order.InTransitAt,
        order.CompletedAt,
        order.AssignedRiderId,
        order.Version,
        order.CreatedAt,
        order.UpdatedAt,
        order.AssignedRiderId != null
            && order.PickedUpAt != null
            && order.Status is OrderStatus.PickedUp
                or OrderStatus.InTransit
                or OrderStatus.DeliveryFailed
                or OrderStatus.CancelRequested
                or OrderStatus.SlaBreached
                ? order.AssignedRider?.PhoneNumber
                : null,
        order.AssignedRiderId != null ? order.AssignedRider?.DisplayName : null,
        order.LatestTemperatureC,
        order.IsFlagged,
        order.FlaggedAt,
        order.SampleDecision,
        order.SampleDecisionAt,
        order.SampleDecisionReason);
}

public sealed record OrderPageResponse(
    IReadOnlyList<OrderResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record SiteSummary(
    Guid Id,
    string Name,
    SiteType Type,
    string Address,
    double Latitude,
    double Longitude);

public sealed record SitePageResponse(
    IReadOnlyList<SiteSummary> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record CancelOrderResponse(
    Guid Id,
    OrderStatus Status,
    decimal Fee,
    int? RuleVersion,
    uint Version,
    DateTimeOffset UpdatedAt);

public sealed record OrderTrackingResponse(
    Guid OrderId,
    Guid? RiderId,
    TrackingPoint? Location,
    string? SimulatedFault = null);

public sealed record TrackingPoint(
    double Latitude,
    double Longitude,
    DateTimeOffset UpdatedAt);

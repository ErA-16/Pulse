namespace Pulse.Orders;

public sealed record CreateOrderResponse(
    Guid Id,
    OrderStatus Status,
    Priority Priority,
    SampleType SampleType,
    Guid PickupSiteId,
    Guid DropoffSiteId,
    decimal Price,
    DateTimeOffset DeadlineAt,
    uint Version,
    DateTimeOffset CreatedAt)
{
    public static CreateOrderResponse From(Order order) => new(
        order.Id,
        order.Status,
        order.Priority,
        order.SampleType,
        order.PickupSiteId,
        order.DropoffSiteId,
        order.Price,
        order.DeadlineAt,
        order.Version,
        order.CreatedAt);
}

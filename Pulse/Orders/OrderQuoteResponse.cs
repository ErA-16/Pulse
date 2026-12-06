namespace Pulse.Orders;

public sealed record OrderPriorityQuote(
    Priority Priority,
    decimal Multiplier,
    decimal Price,
    int DeadlineMinutes);

public sealed record OrderQuoteResponse(
    double DistanceKm,
    decimal BaseFeeNgn,
    decimal DistanceFeeNgn,
    IReadOnlyList<OrderPriorityQuote> Options);

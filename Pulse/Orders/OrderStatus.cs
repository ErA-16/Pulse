namespace Pulse.Orders;

public enum OrderStatus
{
    Pending,
    Offered,
    Accepted,
    PickedUp,
    InTransit,
    Delivered,
    DeliveryFailed,
    CancelRequested,
    Cancelled,
    SlaBreached
}

public static class OrderStatusParser
{
    public static bool TryParse(string? value, out OrderStatus? status)
    {
        status = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var normalized = value.Replace("_", string.Empty).Trim();

        if (long.TryParse(normalized, out _))
        {
            return false;
        }

        if (!Enum.TryParse<OrderStatus>(normalized, true, out var parsed)
            || !Enum.IsDefined(parsed))
        {
            return false;
        }

        status = parsed;
        return true;
    }

    public static bool TryParseFinished(string? value, out OrderStatus? status)
    {
        if (!TryParse(value, out status))
        {
            return false;
        }

        return status is null
            or OrderStatus.Delivered
            or OrderStatus.DeliveryFailed
            or OrderStatus.Cancelled;
    }
}

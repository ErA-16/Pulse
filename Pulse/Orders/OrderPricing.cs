namespace Pulse.Orders;

public static class OrderPricing
{
    private const double EarthRadiusKm = 6371;

    public static double DistanceKm(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
    {
        var lat1 = fromLatitude * Math.PI / 180;
        var lat2 = toLatitude * Math.PI / 180;
        var latDelta = (toLatitude - fromLatitude) * Math.PI / 180;
        var lonDelta = (toLongitude - fromLongitude) * Math.PI / 180;

        var a = Math.Sin(latDelta / 2) * Math.Sin(latDelta / 2)
                + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(lonDelta / 2) * Math.Sin(lonDelta / 2);

        return 2 * EarthRadiusKm * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    public static decimal PriceFor(double distanceKm, Priority priority, OrderSettings settings)
    {
        if (!settings.Multipliers.TryGetValue(priority, out var multiplier))
        {
            throw new InvalidOperationException($"No price multiplier is set for {priority}.");
        }

        return Math.Round((settings.BaseFeeNgn + settings.FeePerKmNgn * (decimal)distanceKm) * multiplier, 2, MidpointRounding.AwayFromZero);
    }

    public static DateTimeOffset DeadlineFor(Priority priority, DateTimeOffset utcNow, OrderSettings settings)
    {
        if (!settings.DeadlineMinutes.TryGetValue(priority, out var minutes))
        {
            throw new InvalidOperationException($"No deadline is set for {priority}.");
        }

        var deadline = utcNow.AddMinutes(minutes);
        if (deadline > utcNow.AddDays(2))
        {
            throw new InvalidOperationException($"The {priority} deadline must stay within two days.");
        }

        return deadline;
    }

    public static decimal CancellationFeeBeforePickup(decimal price, CancellationRule rule)
    {
        var percentFee = price * rule.CancellationFeePercentBeforePickup / 100m;
        return Math.Round(Math.Min(price, Math.Max(percentFee, rule.CancellationMinimumFeeNgn)), 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CancellationFeeAfterPickup(decimal price, double distanceKm, CancellationRule rule, OrderSettings settings)
    {
        var percentFee = price * rule.CancellationFeePercentAfterPickup / 100m;
        var returnCost = settings.FeePerKmNgn * (decimal)distanceKm;
        return Math.Round(Math.Min(price, percentFee + returnCost), 2, MidpointRounding.AwayFromZero);
    }
}

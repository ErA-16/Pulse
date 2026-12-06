namespace Pulse.Orders;

public sealed class OrderSettings
{
    public const string SectionName = "OrderSettings";

        public static bool IsValid(OrderSettings settings)
    {
        if (settings.BaseFeeNgn < 0 || settings.BaseFeeNgn > 1_000_000m || settings.FeePerKmNgn < 0 || settings.FeePerKmNgn > 1_000_000m)
        {
            return false;
        }

        if (settings.TemperatureMinC < -50m || settings.TemperatureMinC > 50m
            || settings.TemperatureMaxC < -50m || settings.TemperatureMaxC > 50m
            || settings.TemperatureMinC >= settings.TemperatureMaxC)
        {
            return false;
        }

        foreach (var priority in Enum.GetValues<Priority>())
        {
            if (!settings.Multipliers.TryGetValue(priority, out var multiplier) || multiplier <= 0 || multiplier > 10m)
            {
                return false;
            }

            if (!settings.DeadlineMinutes.TryGetValue(priority, out var minutes) || minutes < 1 || minutes > 2880)
            {
                return false;
            }

            var worstCasePrice = (settings.BaseFeeNgn + settings.FeePerKmNgn * 20_015m) * multiplier;
            if (worstCasePrice > 9_999_999_999.99m)
            {
                return false;
            }
        }

        return true;
    }

    public decimal BaseFeeNgn { get; init; } = 2000;
    public decimal FeePerKmNgn { get; init; } = 250;
    public Dictionary<Priority, decimal> Multipliers { get; init; } = new()
    {
        [Priority.Stat] = 2.0m,
        [Priority.Urgent] = 1.5m,
        [Priority.Routine] = 1.0m
    };
    public Dictionary<Priority, int> DeadlineMinutes { get; init; } = new()
    {
        [Priority.Stat] = 90,
        [Priority.Urgent] = 240,
        [Priority.Routine] = 1440
    };

    public decimal TemperatureMinC { get; init; } = 2.0m;
    public decimal TemperatureMaxC { get; init; } = 8.0m;
}

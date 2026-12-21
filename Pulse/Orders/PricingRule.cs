namespace Pulse.Orders;

public sealed class PricingRule
{
    public int Version { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public decimal BaseFeeNgn { get; set; }
    public decimal FeePerKmNgn { get; set; }
    public decimal RoutineMultiplier { get; set; }
    public decimal UrgentMultiplier { get; set; }
    public decimal StatMultiplier { get; set; }
    public int RoutineDeadlineMinutes { get; set; }
    public int UrgentDeadlineMinutes { get; set; }
    public int StatDeadlineMinutes { get; set; }
    public decimal TemperatureMinC { get; set; }
    public decimal TemperatureMaxC { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string CreatedBy { get; set; } = null!;
    public string? Notes { get; set; }

    public OrderSettings ToSettings()
    {
        return new OrderSettings
        {
            BaseFeeNgn = BaseFeeNgn,
            FeePerKmNgn = FeePerKmNgn,
            Multipliers = new Dictionary<Priority, decimal>
            {
                [Priority.Routine] = RoutineMultiplier,
                [Priority.Urgent] = UrgentMultiplier,
                [Priority.Stat] = StatMultiplier
            },
            DeadlineMinutes = new Dictionary<Priority, int>
            {
                [Priority.Routine] = RoutineDeadlineMinutes,
                [Priority.Urgent] = UrgentDeadlineMinutes,
                [Priority.Stat] = StatDeadlineMinutes
            },
            TemperatureMinC = TemperatureMinC,
            TemperatureMaxC = TemperatureMaxC
        };
    }
}

using Pulse.Orders;

namespace Pulse.Demo;

public enum DemoScenario
{
    Normal,
    Late,
    Offline,
    LowTemperature,
    HighTemperature,
    DelayedLowTemperature
}

public sealed class DemoSimulationSettings
{
    public const string SectionName = "DemoSimulation";

    public bool Enabled { get; init; } = true;
    public int PollIntervalSeconds { get; init; } = 2;
    public int BatchSize { get; init; } = 20;
    public int AcceptDelaySeconds { get; init; } = 3;
    public int PickupDelaySeconds { get; init; } = 5;
    public int InTransitDelaySeconds { get; init; } = 8;
    public int DeliveredDelaySeconds { get; init; } = 12;
    public int LocationUpdateSeconds { get; init; } = 2;
    public int LateExtraDelaySeconds { get; init; } = 20;
    public int OfflineAfterInTransitSeconds { get; init; } = 2;
    public int OfflineDurationSeconds { get; init; } = 10;
    public int TemperatureReportIntervalSeconds { get; init; } = 3;
    public int NormalScenarioPercent { get; init; } = 50;
    public int LateScenarioPercent { get; init; } = 10;
    public int OfflineScenarioPercent { get; init; } = 10;
    public int LowTemperatureScenarioPercent { get; init; } = 10;
    public int HighTemperatureScenarioPercent { get; init; } = 10;
    public int CombinationScenarioPercent { get; init; } = 10;

    public static bool IsValid(DemoSimulationSettings settings)
    {
        var scenarioTotal = settings.NormalScenarioPercent
            + settings.LateScenarioPercent
            + settings.OfflineScenarioPercent
            + settings.LowTemperatureScenarioPercent
            + settings.HighTemperatureScenarioPercent
            + settings.CombinationScenarioPercent;

        return settings.PollIntervalSeconds >= 1
            && settings.PollIntervalSeconds <= 60
            && settings.BatchSize >= 1
            && settings.BatchSize <= 100
            && settings.AcceptDelaySeconds >= 0
            && settings.AcceptDelaySeconds <= 300
            && settings.PickupDelaySeconds >= 0
            && settings.PickupDelaySeconds <= 3600
            && settings.InTransitDelaySeconds >= 0
            && settings.InTransitDelaySeconds <= 3600
            && settings.DeliveredDelaySeconds >= 1
            && settings.DeliveredDelaySeconds <= 3600
            && settings.LocationUpdateSeconds >= 1
            && settings.LocationUpdateSeconds <= 60
            && settings.LateExtraDelaySeconds >= 0
            && settings.LateExtraDelaySeconds <= 3600
            && settings.OfflineAfterInTransitSeconds >= 0
            && settings.OfflineAfterInTransitSeconds <= 3600
            && settings.OfflineDurationSeconds >= 1
            && settings.OfflineDurationSeconds <= 3600
            && settings.TemperatureReportIntervalSeconds >= 1
            && settings.TemperatureReportIntervalSeconds <= 60
            && settings.NormalScenarioPercent >= 0
            && settings.LateScenarioPercent >= 0
            && settings.OfflineScenarioPercent >= 0
            && settings.LowTemperatureScenarioPercent >= 0
            && settings.HighTemperatureScenarioPercent >= 0
            && settings.CombinationScenarioPercent >= 0
            && scenarioTotal == 100;
    }

    public static DemoScenario GetScenario(Guid orderId, DemoSimulationSettings settings)
    {
        var roll = orderId.ToByteArray()[0] % 100;
        var cursor = settings.NormalScenarioPercent;

        if (roll < cursor)
        {
            return DemoScenario.Normal;
        }

        cursor += settings.LateScenarioPercent;
        if (roll < cursor)
        {
            return DemoScenario.Late;
        }

        cursor += settings.OfflineScenarioPercent;
        if (roll < cursor)
        {
            return DemoScenario.Offline;
        }

        cursor += settings.LowTemperatureScenarioPercent;
        if (roll < cursor)
        {
            return DemoScenario.LowTemperature;
        }

        cursor += settings.HighTemperatureScenarioPercent;
        if (roll < cursor)
        {
            return DemoScenario.HighTemperature;
        }

        cursor += settings.CombinationScenarioPercent;
        if (roll < cursor)
        {
            return DemoScenario.DelayedLowTemperature;
        }

        return DemoScenario.Normal;
    }

    public static bool IsTemperatureScenario(DemoScenario scenario)
    {
        return scenario is DemoScenario.LowTemperature
            or DemoScenario.HighTemperature
            or DemoScenario.DelayedLowTemperature;
    }

    public static bool IsLateScenario(DemoScenario scenario)
    {
        return scenario is DemoScenario.Late or DemoScenario.DelayedLowTemperature;
    }

    public static bool IsOfflineScenario(DemoScenario scenario)
    {
        return scenario is DemoScenario.Offline;
    }

    public static string? GetFaultLabel(DemoScenario scenario)
    {
        return scenario switch
        {
            DemoScenario.Late => "Simulated: delayed",
            DemoScenario.Offline => "Simulated: rider offline",
            DemoScenario.LowTemperature => "Simulated: low temperature",
            DemoScenario.HighTemperature => "Simulated: high temperature",
            DemoScenario.DelayedLowTemperature => "Simulated: delayed + low temperature",
            _ => null
        };
    }

    public static string? GetActiveFault(
        DemoScenario scenario,
        OrderStatus status,
        DateTimeOffset? pickedUpAt,
        DateTimeOffset? inTransitAt,
        DateTimeOffset? completedAt,
        DateTimeOffset utcNow,
        DemoSimulationSettings settings)
    {
        if (scenario == DemoScenario.Normal)
        {
            return null;
        }

        if (IsTemperatureScenario(scenario))
        {
            var temperatureAt = pickedUpAt?.AddSeconds(settings.InTransitDelaySeconds);
            if (temperatureAt is not null && utcNow >= temperatureAt.Value)
            {
                return GetFaultLabel(scenario);
            }

            return null;
        }

        if (scenario == DemoScenario.Offline)
        {
            var offlineStart = inTransitAt?.AddSeconds(settings.OfflineAfterInTransitSeconds);
            if (offlineStart is not null && utcNow >= offlineStart.Value
                && (status == OrderStatus.InTransit
                    || status == OrderStatus.Delivered
                    || status == OrderStatus.DeliveryFailed
                    || status == OrderStatus.SlaBreached))
            {
                return GetFaultLabel(scenario);
            }

            return null;
        }

        if (IsLateScenario(scenario))
        {
            var delayedAt = inTransitAt?.AddSeconds(settings.DeliveredDelaySeconds);
            if (delayedAt is not null && utcNow >= delayedAt.Value
                && (status == OrderStatus.InTransit || completedAt is not null))
            {
                return GetFaultLabel(scenario);
            }
        }

        return null;
    }
}

namespace Pulse.Demo;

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

    public static bool IsValid(DemoSimulationSettings settings)
    {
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
            && settings.LocationUpdateSeconds <= 60;
    }
}

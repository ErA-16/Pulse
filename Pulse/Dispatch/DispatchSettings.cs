namespace Pulse.Dispatch;

public sealed class DispatchSettings
{
    public const string SectionName = "Dispatch";

    public bool Enabled { get; init; } = true;
    public int OfferExpirySeconds { get; init; } = 120;
    public int ReofferDelaySeconds { get; init; } = 60;
    public int PollIntervalSeconds { get; init; } = 5;
    public int BatchSize { get; init; } = 50;

    public static bool IsValid(DispatchSettings settings)
    {
        return settings.OfferExpirySeconds >= 10
            && settings.OfferExpirySeconds <= 3600
            && settings.ReofferDelaySeconds >= 1
            && settings.ReofferDelaySeconds <= 3600
            && settings.PollIntervalSeconds >= 1
            && settings.PollIntervalSeconds <= 60
            && settings.BatchSize >= 1
            && settings.BatchSize <= 500;
    }
}

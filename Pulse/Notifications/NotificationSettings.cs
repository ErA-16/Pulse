namespace Pulse.Notifications;

public sealed class NotificationSettings
{
    public const string SectionName = "Notifications";

    public bool Enabled { get; init; } = true;
    public int PollIntervalSeconds { get; init; } = 2;
    public int BatchSize { get; init; } = 50;

    public static bool IsValid(NotificationSettings settings)
    {
        return settings.PollIntervalSeconds >= 1
            && settings.PollIntervalSeconds <= 60
            && settings.BatchSize >= 1
            && settings.BatchSize <= 500;
    }
}

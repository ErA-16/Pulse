namespace Pulse.Demo;

public sealed class DemoSettings
{
    public const string SectionName = "Demo";

    public bool Enabled { get; init; }
    public bool AllowRiderSignup { get; init; } = true;
    public bool SeedRiders { get; init; }
    public string? RiderPassword { get; init; }
    public List<DemoRiderSettings> Riders { get; init; } = new();

    public static bool IsValid(DemoSettings settings)
    {
        if (!settings.Enabled || !settings.SeedRiders)
        {
            return true;
        }

        if (settings.Riders.Count == 0)
        {
            return false;
        }

        foreach (var rider in settings.Riders)
        {
            if (string.IsNullOrWhiteSpace(rider.Email) || string.IsNullOrWhiteSpace(rider.PhoneNumber))
            {
                return false;
            }
        }

        return true;
    }
}

public sealed class DemoRiderSettings
{
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
}

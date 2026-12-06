namespace Pulse.Notifications;

public sealed class EmailSettings
{
    public const string SectionName = "Email";

    public bool Enabled { get; init; }
    public ResendSettings Resend { get; init; } = new();
    public int MaxAttempts { get; init; } = 5;
    public int RetryDelaySeconds { get; init; } = 60;
    public int BatchSize { get; init; } = 20;
    public int TimeoutSeconds { get; init; } = 10;

    public static bool IsValid(EmailSettings settings)
    {
        if (settings.MaxAttempts < 1 || settings.MaxAttempts > 10)
        {
            return false;
        }

        if (settings.RetryDelaySeconds < 1 || settings.RetryDelaySeconds > 3600)
        {
            return false;
        }

        if (settings.BatchSize < 1 || settings.BatchSize > 100)
        {
            return false;
        }

        if (settings.TimeoutSeconds < 1 || settings.TimeoutSeconds > 60)
        {
            return false;
        }

        if (!Uri.TryCreate(settings.Resend.BaseUrl, UriKind.Absolute, out var baseUri)
            || (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        if (!settings.Enabled)
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(settings.Resend.ApiKey)
            && !string.IsNullOrWhiteSpace(settings.Resend.FromAddress)
            && settings.Resend.FromAddress.Length <= 320;
    }
}

public sealed class ResendSettings
{
    public string? ApiKey { get; init; }
    public string? FromAddress { get; init; }
    public string BaseUrl { get; init; } = "https://api.resend.com";
}

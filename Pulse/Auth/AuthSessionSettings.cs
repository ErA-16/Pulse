namespace Pulse.Auth;

public sealed class AuthSessionSettings
{
    public const string SectionName = "AuthSession";

    public string CookieName { get; set; } = "pulse_session";
    public int IdleTimeoutMinutes { get; set; } = 30;
    public int AbsoluteTimeoutDays { get; set; } = 7;
    public int CleanupIntervalMinutes { get; set; } = 15;
    public bool CsrfEnabled { get; set; } = true;

    public static bool IsValid(AuthSessionSettings settings)
    {
        return !string.IsNullOrWhiteSpace(settings.CookieName)
            && settings.CookieName.Length <= 128
            && settings.IdleTimeoutMinutes is >= 1 and <= 1440
            && settings.AbsoluteTimeoutDays is >= 1 and <= 365
            && settings.CleanupIntervalMinutes is >= 1 and <= 1440
            && settings.AbsoluteTimeoutDays * 24 * 60 > settings.IdleTimeoutMinutes;
    }
}

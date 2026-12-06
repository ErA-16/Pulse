namespace Pulse.Routing;

public sealed class OpenRouteServiceSettings
{
    public const string SectionName = "OpenRouteService";

    public string BaseUrl { get; init; } = "https://api.heigit.org";
    public string ApiKey { get; init; } = string.Empty;
    public int TimeoutSeconds { get; init; } = 5;

    public static bool IsValid(OpenRouteServiceSettings settings)
    {
        return Uri.TryCreate(settings.BaseUrl, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && settings.TimeoutSeconds >= 1
            && settings.TimeoutSeconds <= 30;
    }
}

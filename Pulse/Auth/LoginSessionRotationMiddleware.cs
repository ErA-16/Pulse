using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Pulse.Auth;

public sealed class LoginSessionRotationMiddleware(
    RequestDelegate next,
    IOptionsMonitor<CookieAuthenticationOptions> cookieOptions)
{
    internal const string OldSessionKeyItem = "Pulse.Auth.ReplacedSessionKey";

    private const string SessionIdClaim = "Microsoft.AspNetCore.Authentication.Cookies-SessionId";

    public Task InvokeAsync(HttpContext context)
    {
        if (HttpMethods.IsPost(context.Request.Method) && IsLoginPath(context.Request.Path))
        {
            HideSessionCookie(context);
        }

        return next(context);
    }

    private static bool IsLoginPath(PathString path)
    {
        return string.Equals(
            path.Value?.TrimEnd('/'),
            "/api/v1/auth/login",
            StringComparison.OrdinalIgnoreCase);
    }

    private void HideSessionCookie(HttpContext context)
    {
        var options = cookieOptions.Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var cookieName = options.Cookie.Name;

        if (string.IsNullOrEmpty(cookieName))
        {
            return;
        }

        var headers = context.Request.Headers.Cookie;
        if (StringValues.IsNullOrEmpty(headers))
        {
            return;
        }

        string? sessionValue = null;
        var keptHeaders = new List<string>();

        foreach (var header in headers)
        {
            if (string.IsNullOrEmpty(header))
            {
                continue;
            }

            var keptParts = new List<string>();

            foreach (var part in header.Split(';'))
            {
                var trimmed = part.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                var separator = trimmed.IndexOf('=');
                var name = separator < 0 ? trimmed : trimmed[..separator].Trim();

                if (separator >= 0 && string.Equals(name, cookieName, StringComparison.Ordinal))
                {
                    sessionValue = trimmed[(separator + 1)..];
                    continue;
                }

                keptParts.Add(trimmed);
            }

            if (keptParts.Count > 0)
            {
                keptHeaders.Add(string.Join("; ", keptParts));
            }
        }

        if (sessionValue is null)
        {
            return;
        }

        if (keptHeaders.Count == 0)
        {
            context.Request.Headers.Remove("Cookie");
        }
        else
        {
            context.Request.Headers.Cookie = new StringValues(keptHeaders.ToArray());
        }

        var binding = context.Features.Get<ITlsTokenBindingFeature>()?.GetProvidedTokenBindingId();
        var purpose = binding is null ? null : Convert.ToBase64String(binding);
        var ticket = options.TicketDataFormat.Unprotect(sessionValue, purpose);
        var sessionKey = ticket?.Principal.FindFirst(SessionIdClaim)?.Value;

        if (!string.IsNullOrEmpty(sessionKey))
        {
            context.Items[OldSessionKeyItem] = sessionKey;
        }
    }
}

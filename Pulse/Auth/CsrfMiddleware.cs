using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Pulse.Common;

namespace Pulse.Auth;

public sealed class CsrfMiddleware(
    RequestDelegate next,
    IOptions<AuthSessionSettings> settings,
    ILogger<CsrfMiddleware> logger,
    IConfiguration configuration)
{
    public const string CookieName = "pulse_csrf";
    public const string HeaderName = "X-CSRF-Token";

    private readonly string _frontendOrigin = configuration["Cors:FrontendOrigin"] ?? "http://localhost:5173";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!settings.Value.CsrfEnabled
            || IsSafeMethod(context.Request.Method)
            || context.Request.Headers.ContainsKey("Authorization"))
        {
            await next(context);
            return;
        }

        var origin = context.Request.Headers.Origin.FirstOrDefault();
        if (origin is not null && !string.Equals(origin, _frontendOrigin, StringComparison.OrdinalIgnoreCase))
        {
            await RejectAsync(context, "request origin is not allowed");
            return;
        }

        var cookieToken = context.Request.Cookies[CookieName];
        var headerToken = context.Request.Headers[HeaderName].FirstOrDefault();

        if (!TokensMatch(cookieToken, headerToken))
        {
            await RejectAsync(context, "CSRF token is missing or invalid");
            return;
        }

        await next(context);
    }

    private static bool IsSafeMethod(string method)
    {
        return HttpMethods.IsGet(method)
            || HttpMethods.IsHead(method)
            || HttpMethods.IsOptions(method)
            || HttpMethods.IsTrace(method);
    }

    private static bool TokensMatch(string? cookieToken, string? headerToken)
    {
        if (string.IsNullOrEmpty(cookieToken) || string.IsNullOrEmpty(headerToken))
        {
            return false;
        }

        var cookieBytes = Encoding.UTF8.GetBytes(cookieToken);
        var headerBytes = Encoding.UTF8.GetBytes(headerToken);

        return cookieBytes.Length == headerBytes.Length
            && CryptographicOperations.FixedTimeEquals(cookieBytes, headerBytes);
    }

    private async Task RejectAsync(HttpContext context, string reason)
    {
        logger.LogWarning(
            "Rejected {Method} {Path} with correlation id {CorrelationId}: {Reason}.",
            context.Request.Method,
            context.Request.Path,
            context.TraceIdentifier,
            reason);

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(
            new ApiError("CSRF_FAILED", "Your request could not be verified. Refresh the page and try again."),
            context.RequestAborted);
    }
}

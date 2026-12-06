using System.Text.RegularExpressions;

namespace Pulse.Common;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private static readonly Regex AllowedCorrelationId = new("^[A-Za-z0-9._:-]{1,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task InvokeAsync(HttpContext context)
    {
        var provided = context.Request.Headers["X-Correlation-Id"].FirstOrDefault();
        var correlationId = provided is not null && AllowedCorrelationId.IsMatch(provided)
            ? provided
            : Guid.NewGuid().ToString();

        context.Response.Headers["X-Correlation-Id"] = correlationId;
        context.TraceIdentifier = correlationId;

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}

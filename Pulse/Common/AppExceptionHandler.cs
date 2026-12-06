using Microsoft.AspNetCore.Diagnostics;
using BadHttpRequestException = Microsoft.AspNetCore.Http.BadHttpRequestException;

namespace Pulse.Common;

public sealed class AppExceptionHandler(ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, error) = exception switch
        {
            ApiException e => (e.StatusCode, new ApiError(e.Code, e.Message)),
            BadHttpRequestException e when e.StatusCode == StatusCodes.Status413PayloadTooLarge
                => (e.StatusCode, new ApiError("REQUEST_BODY_TOO_LARGE", "The request body is too large.")),
            BadHttpRequestException e
                => (e.StatusCode, new ApiError("INVALID_REQUEST", "The request could not be read.")),
            _ => (StatusCodes.Status500InternalServerError, new ApiError("INTERNAL_ERROR", "Something went wrong on our side."))
        };

        if (exception is ApiException or BadHttpRequestException)
        {
            logger.LogWarning("Request failed with status {Status} and code {Code}: {Message}", status, error.Code, error.Message);
        }
        else
        {
            logger.LogError(exception, "Unhandled exception returned as {Status}", status);
        }

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(error, cancellationToken);
        return true;
    }
}

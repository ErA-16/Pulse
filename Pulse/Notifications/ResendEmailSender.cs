using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace Pulse.Notifications;

public sealed class ResendEmailSender(
    HttpClient httpClient,
    IOptions<EmailSettings> options,
    ILogger<ResendEmailSender> logger)
{
    public async Task SendPasswordResetAsync(
        string emailAddress,
        string resetUrl,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            throw new InvalidOperationException("Email delivery is not enabled.");
        }

        var apiKey = settings.Resend.ApiKey;
        var fromAddress = settings.Resend.FromAddress;

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fromAddress))
        {
            throw new InvalidOperationException("Resend is not configured.");
        }

        var baseUrl = settings.Resend.BaseUrl.TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            from = fromAddress,
            to = new[] { emailAddress },
            subject = "Reset your Pulse password",
            text = $"Use this link to choose a new Pulse password:\n\n{resetUrl}\n\nThis link expires in 1 hour. If you did not ask for this, ignore this email."
        });

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Resend rejected a password reset email with status {StatusCode}.",
                (int)response.StatusCode);

            throw new HttpRequestException(
                $"Resend returned {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        logger.LogInformation("Sent a password reset email.");
    }

    public async Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(notification.EmailAddress))
        {
            throw new InvalidOperationException("The notification has no email address.");
        }

        var apiKey = settings.Resend.ApiKey;
        var fromAddress = settings.Resend.FromAddress;

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fromAddress))
        {
            throw new InvalidOperationException("Resend is not configured.");
        }

        var baseUrl = settings.Resend.BaseUrl.TrimEnd('/');
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", notification.Id.ToString());
        request.Content = JsonContent.Create(new
        {
            from = fromAddress,
            to = new[] { notification.EmailAddress },
            subject = notification.Title,
            text = notification.Body
        });

        using var response = await httpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Resend rejected notification {NotificationId} with status {StatusCode}.",
                notification.Id,
                (int)response.StatusCode);

            throw new HttpRequestException(
                $"Resend returned {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        logger.LogInformation("Sent email for notification {NotificationId}.", notification.Id);
    }
}

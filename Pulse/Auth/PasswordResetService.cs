using Microsoft.EntityFrameworkCore;
using Pulse.Admin;
using Pulse.Data;
using Pulse.Notifications;

namespace Pulse.Auth;

public sealed class PasswordResetService(
    AppDbContext db,
    Auth0AdminClient auth0,
    ResendEmailSender emailSender,
    ILogger<PasswordResetService> logger)
{
    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        try
        {
            var hospitalExists = await db.Hospitals.AsNoTracking()
                .AnyAsync(h => h.OwnerEmail == email, cancellationToken);

            var riderExists = !hospitalExists && await db.Riders.AsNoTracking()
                .AnyAsync(
                    r => r.Email == email && r.ApprovalStatus != RiderApprovalStatus.Rejected,
                    cancellationToken);

            if (!hospitalExists && !riderExists)
            {
                logger.LogInformation("Password reset requested for an unknown account.");
                return;
            }

            var auth0UserId = await auth0.FindUserIdByEmailAsync(email, cancellationToken);

            if (auth0UserId is null)
            {
                logger.LogWarning("Password reset requested for an account with no Auth0 user.");
                return;
            }

            var resetUrl = await auth0.CreatePasswordResetTicketAsync(
                auth0UserId,
                cancellationToken);

            await emailSender.SendPasswordResetAsync(email, resetUrl, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Password reset request could not be completed.");
        }
    }
}

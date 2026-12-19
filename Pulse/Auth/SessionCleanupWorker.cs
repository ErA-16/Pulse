using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulse.Data;

namespace Pulse.Auth;

public sealed class SessionCleanupWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<AuthSessionSettings> settings,
    TimeProvider timeProvider,
    ILogger<SessionCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(settings.Value.CleanupIntervalMinutes),
            timeProvider);

        while (!stoppingToken.IsCancellationRequested)
        {
            await CleanupAsync(stoppingToken);

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        try
        {
            var now = timeProvider.GetUtcNow();
            var idleCutoff = now.AddMinutes(-settings.Value.IdleTimeoutMinutes);

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var deleted = await db.AuthSessions
                .Where(session => session.ExpiresAt <= now || session.LastSeenAt <= idleCutoff)
                .ExecuteDeleteAsync(cancellationToken);

            if (deleted > 0)
            {
                logger.LogInformation("Removed {Count} expired auth sessions.", deleted);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not clean up expired auth sessions.");
        }
    }
}

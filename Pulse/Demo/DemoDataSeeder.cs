using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pulse.Admin;
using Pulse.Auth;
using Pulse.Common;
using Pulse.Data;
using Pulse.Dispatch;

namespace Pulse.Demo;

public sealed class DemoDataSeeder(
    IServiceScopeFactory scopeFactory,
    IOptions<DemoSettings> options,
    TimeProvider timeProvider,
    ILogger<DemoDataSeeder> logger) : BackgroundService
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private static readonly string[] NamePool =
    [
        "Tunde Adebayo",
        "Chioma Okafor",
        "Emeka Nwosu",
        "Aisha Bello",
        "Femi Adeyemi",
        "Ngozi Eze",
        "Kunle Balogun",
        "Amaka Obi",
        "Seyi Ogunleye",
        "Zainab Musa",
        "Bola Ajayi",
        "Ifeoma Nnamdi",
        "Tobi Oladipo",
        "Halima Yusuf",
        "Chinedu Okeke",
        "Yemi Ojo",
        "Adaobi Uche",
        "Ibrahim Lawal",
        "Bisi Adeleke",
        "Uche Mba"
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.Enabled || !settings.SeedRiders)
        {
            logger.LogInformation("Demo rider seeding is disabled.");
            return;
        }

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await SeedAsync(settings, stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Demo rider seeding attempt {Attempt} failed.", attempt);

                if (attempt < MaxAttempts)
                {
                    await Task.Delay(RetryDelay, stoppingToken);
                }
            }
        }

        logger.LogError("Demo rider seeding failed after {Attempts} attempts.", MaxAttempts);
    }

    private async Task SeedAsync(DemoSettings settings, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var auth0 = scope.ServiceProvider.GetRequiredService<Auth0AdminClient>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var existingNames = await db.Riders.AsNoTracking()
            .Where(r => r.DisplayName != null)
            .Select(r => r.DisplayName!)
            .ToListAsync(cancellationToken);

        foreach (var name in existingNames)
        {
            usedNames.Add(name);
        }

        var riderIndex = 0;

        foreach (var riderSettings in settings.Riders)
        {
            riderIndex++;
            await SeedRiderAsync(db, auth0, settings.RiderPassword, riderSettings, usedNames, riderIndex, cancellationToken);
        }
    }

    private async Task SeedRiderAsync(
        AppDbContext db,
        Auth0AdminClient auth0,
        string? password,
        DemoRiderSettings riderSettings,
        ISet<string> usedNames,
        int riderIndex,
        CancellationToken cancellationToken)
    {
        var email = riderSettings.Email.Trim().ToLowerInvariant();
        var phoneNumber = riderSettings.PhoneNumber.Trim();

        string? auth0UserId = null;
        var createdAuth0User = false;

        try
        {
            var rider = await db.Riders
                .FirstOrDefaultAsync(r => r.Email == email, cancellationToken);

            auth0UserId = await auth0.FindUserIdByEmailAsync(email, cancellationToken);

            var riderId = rider?.Id ?? Guid.NewGuid();

            if (auth0UserId is null)
            {
                if (string.IsNullOrWhiteSpace(password))
                {
                    logger.LogWarning("Demo rider {Email} was skipped because the Auth0 user is missing and no seed password is configured.", email);
                    return;
                }

                try
                {
                    auth0UserId = await auth0.CreateRiderUserAsync(email, password, riderId, cancellationToken);
                    createdAuth0User = true;
                }
                catch (ConflictException)
                {
                    auth0UserId = await auth0.FindUserIdByEmailAsync(email, cancellationToken);
                }
            }

            if (auth0UserId is null)
            {
                throw new InvalidOperationException("The demo rider Auth0 user could not be found or created.");
            }

            if (rider is null)
            {
                rider = await db.Riders
                    .FirstOrDefaultAsync(r => r.Auth0UserId == auth0UserId, cancellationToken);
            }

            var utcNow = timeProvider.GetUtcNow();

            if (rider is null)
            {
                rider = new Rider
                {
                    Id = riderId,
                    Auth0UserId = auth0UserId,
                    Email = email,
                    DisplayName = PickDisplayName(usedNames, riderIndex),
                    PhoneNumber = phoneNumber,
                    ApprovalStatus = RiderApprovalStatus.Approved,
                    ReviewedAt = utcNow,
                    ReviewedBy = "system",
                    IsAvailable = true,
                    CreatedAt = utcNow,
                    UpdatedAt = utcNow
                };
                db.Riders.Add(rider);
            }
            else
            {
                if (!string.Equals(rider.PhoneNumber, phoneNumber, StringComparison.Ordinal))
                {
                    logger.LogWarning("A demo rider keeps its existing phone number because the configured number is different.");
                }

                var changed = false;

                if (!string.Equals(rider.Auth0UserId, auth0UserId, StringComparison.Ordinal))
                {
                    rider.Auth0UserId = auth0UserId;
                    changed = true;
                }

                if (string.IsNullOrWhiteSpace(rider.DisplayName))
                {
                    rider.DisplayName = PickDisplayName(usedNames, riderIndex);
                    changed = true;
                }
                else
                {
                    usedNames.Add(rider.DisplayName);
                }

                if (rider.Email is null)
                {
                    rider.Email = email;
                    changed = true;
                }

                if (rider.ApprovalStatus != RiderApprovalStatus.Approved)
                {
                    rider.ApprovalStatus = RiderApprovalStatus.Approved;
                    rider.ReviewedAt = utcNow;
                    rider.ReviewedBy = "system";
                    rider.RejectionReason = null;
                    changed = true;
                }

                if (!rider.IsAvailable)
                {
                    rider.IsAvailable = true;
                    changed = true;
                }

                if (changed)
                {
                    rider.UpdatedAt = utcNow;
                }
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_phone_number" })
            {
                db.ChangeTracker.Clear();
                await DeleteCreatedUserAsync(auth0, auth0UserId, createdAuth0User);
                logger.LogError("A demo rider was skipped because its phone number is already used by another rider.");
                return;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_auth0_user_id" })
            {
                db.ChangeTracker.Clear();
                await DeleteCreatedUserAsync(auth0, auth0UserId, createdAuth0User);
                logger.LogError("A demo rider was skipped because the Auth0 user is already linked to another rider.");
                return;
            }

            try
            {
                await auth0.EnsureRiderUserAsync(auth0UserId, riderId, true, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Demo rider {RiderId} was saved but its Auth0 metadata could not be updated.", rider.Id);
            }

            logger.LogInformation("Demo rider {RiderId} is ready.", rider.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (createdAuth0User && auth0UserId is not null)
            {
                await auth0.DeleteUserAsync(auth0UserId, CancellationToken.None);
            }

            logger.LogError(ex, "Could not seed a demo rider.");
        }
    }

    private static string PickDisplayName(ISet<string> usedNames, int riderIndex)
    {
        var available = NamePool.Where(name => !usedNames.Contains(name)).ToArray();

        if (available.Length > 0)
        {
            var name = available[Random.Shared.Next(available.Length)];
            usedNames.Add(name);
            return name;
        }

        var fallback = $"Demo Rider {riderIndex}";

        while (usedNames.Contains(fallback))
        {
            riderIndex++;
            fallback = $"Demo Rider {riderIndex}";
        }

        usedNames.Add(fallback);
        return fallback;
    }

    private static Task DeleteCreatedUserAsync(Auth0AdminClient auth0, string userId, bool createdAuth0User)
    {
        return createdAuth0User
            ? auth0.DeleteUserAsync(userId, CancellationToken.None)
            : Task.CompletedTask;
    }
}

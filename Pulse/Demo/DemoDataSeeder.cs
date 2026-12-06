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
        var keycloak = scope.ServiceProvider.GetRequiredService<KeycloakAdminClient>();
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
            await SeedRiderAsync(db, keycloak, settings.RiderPassword, riderSettings, usedNames, riderIndex, cancellationToken);
        }
    }

    private async Task SeedRiderAsync(
        AppDbContext db,
        KeycloakAdminClient keycloak,
        string? password,
        DemoRiderSettings riderSettings,
        ISet<string> usedNames,
        int riderIndex,
        CancellationToken cancellationToken)
    {
        var email = riderSettings.Email.Trim().ToLowerInvariant();
        var phoneNumber = riderSettings.PhoneNumber.Trim();

        Guid? keycloakUserId = null;
        var createdKeycloakUser = false;

        try
        {
            keycloakUserId = await keycloak.FindUserIdByEmailAsync(email, cancellationToken);

            if (keycloakUserId is null)
            {
                if (string.IsNullOrWhiteSpace(password))
                {
                    logger.LogWarning("Demo rider {Email} was skipped because the Keycloak user is missing and no seed password is configured.", email);
                    return;
                }

                try
                {
                    keycloakUserId = await keycloak.CreateRiderUserAsync(email, password, cancellationToken);
                    createdKeycloakUser = true;
                }
                catch (ConflictException)
                {
                    keycloakUserId = await keycloak.FindUserIdByEmailAsync(email, cancellationToken);
                }
            }

            if (keycloakUserId is null)
            {
                throw new InvalidOperationException("The demo rider Keycloak user could not be found or created.");
            }

            var userId = keycloakUserId.Value;

            await keycloak.EnsureRealmRoleAsync(userId, "rider", cancellationToken);

            var rider = await db.Riders
                .FirstOrDefaultAsync(r => r.KeycloakUserId == userId, cancellationToken);

            var utcNow = timeProvider.GetUtcNow();

            if (rider is null)
            {
                rider = new Rider
                {
                    Id = Guid.NewGuid(),
                    KeycloakUserId = userId,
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
                await DeleteCreatedUserAsync(keycloak, userId, createdKeycloakUser);
                logger.LogError("A demo rider was skipped because its phone number is already used by another rider.");
                return;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_keycloak_user_id" })
            {
                db.ChangeTracker.Clear();
                await DeleteCreatedUserAsync(keycloak, userId, createdKeycloakUser);
                logger.LogError("A demo rider was skipped because the Keycloak user is already linked to another rider.");
                return;
            }

            logger.LogInformation("Demo rider {RiderId} is ready.", rider.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (createdKeycloakUser && keycloakUserId is not null)
            {
                await keycloak.DeleteUserAsync(keycloakUserId.Value, CancellationToken.None);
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

    private static Task DeleteCreatedUserAsync(KeycloakAdminClient keycloak, Guid userId, bool createdKeycloakUser)
    {
        return createdKeycloakUser
            ? keycloak.DeleteUserAsync(userId, CancellationToken.None)
            : Task.CompletedTask;
    }
}

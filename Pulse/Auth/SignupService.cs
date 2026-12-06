using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pulse.Admin;
using Pulse.Common;
using Pulse.Data;
using Pulse.Dispatch;

namespace Pulse.Auth;

public sealed class SignupService(
    AppDbContext db,
    KeycloakAdminClient keycloak,
    TimeProvider timeProvider,
    ILogger<SignupService> logger)
{
    private async Task DeleteHospitalRowAsync(Hospital hospital)
    {
        try
        {
            db.Hospitals.Remove(hospital);
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not remove hospital {HospitalId} after a failed signup.", hospital.Id);
        }
    }

    public async Task<SignupResponse> SignupAsync(SignupRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var name = request.HospitalName.Trim();

        logger.LogInformation("Signup started.");

        var hospital = new Hospital
        {
            Id = Guid.NewGuid(),
            Name = name,
            OwnerEmail = email,
            CreatedAt = timeProvider.GetUtcNow()
        };

        db.Hospitals.Add(hospital);

        var databaseStopwatch = Stopwatch.StartNew();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Signup hospital row saved in {ElapsedMs} ms.", databaseStopwatch.ElapsedMilliseconds);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_hospitals_owner_email" })
        {
            db.ChangeTracker.Clear();
            throw new ConflictException("ACCOUNT_EXISTS", "An account with this email already exists.");
        }

        var keycloakStopwatch = Stopwatch.StartNew();

        try
        {
            await keycloak.CreateHospitalUserAsync(email, request.Password, hospital.Id, cancellationToken);
            logger.LogInformation("Signup Keycloak user created in {ElapsedMs} ms.", keycloakStopwatch.ElapsedMilliseconds);
        }
        catch
        {
            await DeleteHospitalRowAsync(hospital);
            throw;
        }

        return new SignupResponse(hospital.Id, hospital.Name, email);
    }

    public async Task<RiderSignupResponse> RiderSignupAsync(RiderSignupRequest request, CancellationToken cancellationToken)
    {
        var displayName = request.DisplayName.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var phoneNumber = request.PhoneNumber.Trim();

        if (displayName.Length < 2)
        {
            throw new BadRequestException("DISPLAY_NAME_REQUIRED", "A rider name is required.");
        }

        var phoneExists = await db.Riders.AsNoTracking()
            .AnyAsync(r => r.PhoneNumber == phoneNumber, cancellationToken);

        if (phoneExists)
        {
            throw new ConflictException("PHONE_NUMBER_ALREADY_REGISTERED", "This phone number is already registered.");
        }

        var keycloakUserId = await keycloak.CreatePendingRiderUserAsync(email, request.Password, cancellationToken);

        var utcNow = timeProvider.GetUtcNow();

        var rider = new Rider
        {
            Id = Guid.NewGuid(),
            KeycloakUserId = keycloakUserId,
            Email = email,
            DisplayName = displayName,
            PhoneNumber = phoneNumber,
            ApprovalStatus = RiderApprovalStatus.Pending,
            IsAvailable = false,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        db.Riders.Add(rider);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_phone_number" })
        {
            db.ChangeTracker.Clear();
            await keycloak.DeleteUserAsync(keycloakUserId, CancellationToken.None);
            throw new ConflictException("PHONE_NUMBER_ALREADY_REGISTERED", "This phone number is already registered.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_email" })
        {
            db.ChangeTracker.Clear();
            await keycloak.DeleteUserAsync(keycloakUserId, CancellationToken.None);
            throw new ConflictException("ACCOUNT_EXISTS", "An account with this email already exists.");
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            await keycloak.DeleteUserAsync(keycloakUserId, CancellationToken.None);

            if (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Could not save rider {RiderId} after creating Keycloak user {KeycloakUserId}.", rider.Id, keycloakUserId);
            }

            throw;
        }

        return new RiderSignupResponse(rider.Id, rider.PhoneNumber, email, "pending_approval");
    }
}

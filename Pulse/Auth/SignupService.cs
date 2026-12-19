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
    Auth0AdminClient auth0,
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

        var auth0Stopwatch = Stopwatch.StartNew();

        try
        {
            await auth0.CreateHospitalUserAsync(email, request.Password, hospital.Id, cancellationToken);
            logger.LogInformation("Signup Auth0 user created in {ElapsedMs} ms.", auth0Stopwatch.ElapsedMilliseconds);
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

        var utcNow = timeProvider.GetUtcNow();

        var rider = new Rider
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = displayName,
            PhoneNumber = phoneNumber,
            ApprovalStatus = RiderApprovalStatus.Pending,
            IsAvailable = false,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        var auth0UserId = await auth0.CreatePendingRiderUserAsync(
            email,
            request.Password,
            rider.Id,
            cancellationToken);

        rider.Auth0UserId = auth0UserId;
        db.Riders.Add(rider);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_phone_number" })
        {
            db.ChangeTracker.Clear();
            await auth0.DeleteUserAsync(auth0UserId, CancellationToken.None);
            throw new ConflictException("PHONE_NUMBER_ALREADY_REGISTERED", "This phone number is already registered.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_riders_email" })
        {
            db.ChangeTracker.Clear();
            await auth0.DeleteUserAsync(auth0UserId, CancellationToken.None);
            throw new ConflictException("ACCOUNT_EXISTS", "An account with this email already exists.");
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            await auth0.DeleteUserAsync(auth0UserId, CancellationToken.None);

            if (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Could not save rider {RiderId} after creating Auth0 user {Auth0UserId}.", rider.Id, auth0UserId);
            }

            throw;
        }

        return new RiderSignupResponse(rider.Id, rider.PhoneNumber, email, "pending_approval");
    }
}

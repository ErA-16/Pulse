using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pulse.Audit;
using Pulse.Common;
using Pulse.Data;
using Pulse.Orders;

namespace Pulse.Hospitals;

public sealed class HospitalSiteService(
    AppDbContext db,
    TimeProvider timeProvider,
    AuditWriter auditWriter)
{
    private static readonly TimeSpan LocationChangeCooldown = TimeSpan.FromDays(3);

    public async Task<SitePageResponse> GetPublicPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var query = db.Sites.AsNoTracking()
            .Where(s => s.HospitalId == null);

        var totalCount = await query.CountAsync(cancellationToken);
        var skip = (long)(page - 1) * pageSize;
        List<SiteSummary> items = [];

        if (skip <= int.MaxValue)
        {
            items = await query
                .OrderBy(s => s.Name)
                .ThenBy(s => s.Id)
                .Skip((int)skip)
                .Take(pageSize)
                .Select(s => new SiteSummary(
                    s.Id,
                    s.Name,
                    s.Type,
                    s.Address,
                    s.Latitude,
                    s.Longitude))
                .ToListAsync(cancellationToken);
        }

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        var response = new SitePageResponse(
            items,
            page,
            pageSize,
            totalCount,
            totalPages);

        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<HospitalSiteResponse?> GetAsync(Guid hospitalId, CancellationToken cancellationToken)
    {
        var site = await db.Sites.AsNoTracking()
            .FirstOrDefaultAsync(s => s.HospitalId == hospitalId, cancellationToken);

        return site is null ? null : ToResponse(site, timeProvider.GetUtcNow());
    }

    public async Task<(HospitalSiteResponse Site, bool Created)> SaveAsync(
        Guid hospitalId,
        SaveHospitalSiteRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.Name!.Trim();
        var address = request.Address!.Trim();

        if (name.Length == 0)
        {
            throw new BadRequestException("VALIDATION_FAILED", "The site name is required.");
        }

        if (address.Length == 0)
        {
            throw new BadRequestException("VALIDATION_FAILED", "The site address is required.");
        }

        var latitude = request.Latitude!.Value;
        var longitude = request.Longitude!.Value;

        for (var attempt = 0; ; attempt++)
        {
            var utcNow = timeProvider.GetUtcNow();
            var site = await db.Sites.AsNoTracking()
                .FirstOrDefaultAsync(s => s.HospitalId == hospitalId, cancellationToken);

            if (site is null)
            {
                var newSite = new Site
                {
                    Id = Guid.NewGuid(),
                    HospitalId = hospitalId,
                    Name = name,
                    Type = SiteType.Hospital,
                    Address = address,
                    Latitude = latitude,
                    Longitude = longitude,
                    LocationChangedAt = utcNow
                };

                db.Sites.Add(newSite);
                db.AuditEvents.Add(auditWriter.Create(
                    AuditActorTypes.Hospital,
                    AuditActions.HospitalSiteCreated,
                    AuditEntityTypes.HospitalSite,
                    newSite.Id.ToString(),
                    new
                    {
                        newSite.Name,
                        newSite.Address,
                        newSite.Latitude,
                        newSite.Longitude
                    }));

                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    return (ToResponse(newSite, utcNow), true);
                }
                catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.HospitalSiteIndexName })
                {
                    db.ChangeTracker.Clear();

                    if (attempt == 0)
                    {
                        continue;
                    }

                    throw new ConflictException("HOSPITAL_SITE_CONFLICT", "The hospital site changed at the same time. Reload and try again.");
                }
            }

            var locationChanged = site.Latitude != latitude || site.Longitude != longitude;
            var nameChanged = site.Name != name;
            var addressChanged = site.Address != address;

            if (!locationChanged && !nameChanged && !addressChanged && site.Type == SiteType.Hospital)
            {
                return (ToResponse(site, utcNow), false);
            }

            if (!locationChanged)
            {
                await using var transaction = await db.Database
                    .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

                var updated = await db.Sites
                    .Where(s => s.Id == site.Id && s.HospitalId == hospitalId)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(s => s.Name, name)
                        .SetProperty(s => s.Address, address)
                        .SetProperty(s => s.Type, SiteType.Hospital), cancellationToken);

                if (updated == 0)
                {
                    if (attempt == 0)
                    {
                        continue;
                    }

                    throw new ConflictException("HOSPITAL_SITE_CONFLICT", "The hospital site changed at the same time. Reload and try again.");
                }

                db.AuditEvents.Add(auditWriter.Create(
                    AuditActorTypes.Hospital,
                    AuditActions.HospitalSiteUpdated,
                    AuditEntityTypes.HospitalSite,
                    site.Id.ToString(),
                    BuildSiteUpdateDetails(site, name, address, null, null)));
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                var saved = await db.Sites.AsNoTracking()
                    .FirstAsync(s => s.Id == site.Id, cancellationToken);

                return (ToResponse(saved, utcNow), false);
            }

            if (NextLocationChangeAt(site.LocationChangedAt, utcNow) is { } nextAllowedAt)
            {
                throw new ConflictException(
                    "HOSPITAL_LOCATION_COOLDOWN",
                    $"The hospital location cannot change again until {nextAllowedAt:u}.");
            }

            await using var locationTransaction = await db.Database
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

            var cutoff = utcNow.Subtract(LocationChangeCooldown);
            var changedRows = await db.Sites
                .Where(s => s.Id == site.Id
                    && s.HospitalId == hospitalId
                    && (s.LocationChangedAt == null || s.LocationChangedAt <= cutoff))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(s => s.Name, name)
                    .SetProperty(s => s.Address, address)
                    .SetProperty(s => s.Type, SiteType.Hospital)
                    .SetProperty(s => s.Latitude, latitude)
                    .SetProperty(s => s.Longitude, longitude)
                    .SetProperty(s => s.LocationChangedAt, utcNow), cancellationToken);

            if (changedRows == 0)
            {
                var current = await db.Sites.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.HospitalId == hospitalId, cancellationToken);

                if (current is null)
                {
                    if (attempt == 0)
                    {
                        continue;
                    }

                    throw new ConflictException("HOSPITAL_SITE_CONFLICT", "The hospital site changed at the same time. Reload and try again.");
                }

                if (current.Latitude == latitude && current.Longitude == longitude)
                {
                    return (ToResponse(current, utcNow), false);
                }

                if (NextLocationChangeAt(current.LocationChangedAt, utcNow) is { } currentNextAllowedAt)
                {
                    throw new ConflictException(
                        "HOSPITAL_LOCATION_COOLDOWN",
                        $"The hospital location cannot change again until {currentNextAllowedAt:u}.");
                }

                if (attempt == 0)
                {
                    continue;
                }

                throw new ConflictException("HOSPITAL_SITE_CONFLICT", "The hospital site changed at the same time. Reload and try again.");
            }

            db.AuditEvents.Add(auditWriter.Create(
                AuditActorTypes.Hospital,
                AuditActions.HospitalSiteUpdated,
                AuditEntityTypes.HospitalSite,
                site.Id.ToString(),
                BuildSiteUpdateDetails(site, name, address, latitude, longitude)));
            await db.SaveChangesAsync(cancellationToken);
            await locationTransaction.CommitAsync(cancellationToken);

            var updatedSite = await db.Sites.AsNoTracking()
                .FirstAsync(s => s.Id == site.Id, cancellationToken);

            return (ToResponse(updatedSite, utcNow), false);
        }
    }

    private static object BuildSiteUpdateDetails(
        Site current,
        string name,
        string address,
        double? latitude,
        double? longitude)
    {
        var changed = new Dictionary<string, object?>();

        if (current.Name != name)
        {
            changed["Name"] = new { Old = current.Name, New = name };
        }

        if (current.Address != address)
        {
            changed["Address"] = new { Old = current.Address, New = address };
        }

        if (latitude is not null && current.Latitude != latitude.Value)
        {
            changed["Latitude"] = new { Old = current.Latitude, New = latitude.Value };
        }

        if (longitude is not null && current.Longitude != longitude.Value)
        {
            changed["Longitude"] = new { Old = current.Longitude, New = longitude.Value };
        }

        return new { Changed = changed };
    }

    private static HospitalSiteResponse ToResponse(Site site, DateTimeOffset utcNow)
    {
        return new HospitalSiteResponse(
            site.Id,
            site.Name,
            site.Type,
            site.Address,
            site.Latitude,
            site.Longitude,
            NextLocationChangeAt(site.LocationChangedAt, utcNow));
    }

    private static DateTimeOffset? NextLocationChangeAt(DateTimeOffset? changedAt, DateTimeOffset utcNow)
    {
        if (changedAt is null)
        {
            return null;
        }

        var next = changedAt.Value.Add(LocationChangeCooldown);
        return utcNow < next ? next : null;
    }
}

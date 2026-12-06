using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pulse.Audit;
using Pulse.Auth;
using Pulse.Common;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Orders;

namespace Pulse.Admin;

public sealed class AdminService(
    AppDbContext db,
    KeycloakAdminClient keycloak,
    CurrentUser user,
    AuditWriter auditWriter,
    TimeProvider timeProvider,
    ILogger<AdminService> logger)
{
    private static readonly OrderStatus[] ActiveOrderStatuses =
    [
        OrderStatus.Accepted,
        OrderStatus.PickedUp,
        OrderStatus.InTransit,
        OrderStatus.CancelRequested,
        OrderStatus.SlaBreached
    ];

    private static string EncodeCursor(long ticks, Guid id)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ticks}:{id:N}"));
    }

    private static string EncodeRuleCursor(long ticks, int version)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ticks}:{version}"));
    }

    private static bool TryDecodeCursor(string? cursor, out DateTimeOffset at, out Guid id)
    {
        at = default;
        id = default;

        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split(':');

            if (parts.Length != 2
                || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                || ticks <= 0
                || !Guid.TryParseExact(parts[1], "N", out id))
            {
                return false;
            }

            at = new DateTimeOffset(ticks, TimeSpan.Zero);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private static bool TryDecodeRuleCursor(string? cursor, out DateTimeOffset at, out int version)
    {
        at = default;
        version = default;

        if (string.IsNullOrWhiteSpace(cursor))
        {
            return false;
        }

        try
        {
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(cursor)).Split(':');

            if (parts.Length != 2
                || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                || ticks <= 0
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out version)
                || version < 1)
            {
                return false;
            }

            at = new DateTimeOffset(ticks, TimeSpan.Zero);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private IQueryable<AdminRiderResponse> ProjectRiders(IQueryable<Rider> riders)
    {
        return riders.Select(r => new AdminRiderResponse(
            r.Id,
            r.Email,
            r.DisplayName,
            r.PhoneNumber,
            r.ApprovalStatus,
            r.IsAvailable,
            r.CreatedAt,
            r.ReviewedAt,
            r.ReviewedBy,
            r.RejectionReason,
            db.Orders
                .Where(o => o.AssignedRiderId == r.Id && ActiveOrderStatuses.Contains(o.Status))
                .Select(o => (Guid?)o.Id)
                .FirstOrDefault()));
    }

    private IQueryable<AdminOrderResponse> ProjectOrderList(IQueryable<Order> orders)
    {
        return orders.Select(o => new AdminOrderResponse(
            o.Id,
            o.Status,
            o.Priority,
            o.SampleType,
            o.HospitalId,
            db.Hospitals.Where(h => h.Id == o.HospitalId).Select(h => h.Name).FirstOrDefault() ?? string.Empty,
            new SiteSummary(
                o.PickupSite.Id,
                o.PickupSite.Name,
                o.PickupSite.Type,
                o.PickupSite.Address,
                o.PickupSite.Latitude,
                o.PickupSite.Longitude),
            new SiteSummary(
                o.DropoffSite.Id,
                o.DropoffSite.Name,
                o.DropoffSite.Type,
                o.DropoffSite.Address,
                o.DropoffSite.Latitude,
                o.DropoffSite.Longitude),
            o.Price,
            o.DeadlineAt,
            o.AcceptedAt,
            o.PickedUpAt,
            o.InTransitAt,
            o.CompletedAt,
            o.AssignedRiderId,
            db.Riders.Where(r => r.Id == o.AssignedRiderId).Select(r => (string?)r.PhoneNumber).FirstOrDefault(),
            db.Riders.Where(r => r.Id == o.AssignedRiderId).Select(r => (string?)r.DisplayName).FirstOrDefault(),
            db.Riders.Where(r => r.Id == o.AssignedRiderId).Select(r => (bool?)r.IsAvailable).FirstOrDefault(),
            o.Version,
            o.CreatedAt,
            o.UpdatedAt,
            (TrackingPoint?)null,
            (AdminOpenOffer?)null));
    }

    private IQueryable<AdminOrderResponse> ProjectOrderDetail(IQueryable<Order> orders)
    {
        return orders.Select(o => new AdminOrderResponse(
            o.Id,
            o.Status,
            o.Priority,
            o.SampleType,
            o.HospitalId,
            db.Hospitals.Where(h => h.Id == o.HospitalId).Select(h => h.Name).FirstOrDefault() ?? string.Empty,
            new SiteSummary(
                o.PickupSite.Id,
                o.PickupSite.Name,
                o.PickupSite.Type,
                o.PickupSite.Address,
                o.PickupSite.Latitude,
                o.PickupSite.Longitude),
            new SiteSummary(
                o.DropoffSite.Id,
                o.DropoffSite.Name,
                o.DropoffSite.Type,
                o.DropoffSite.Address,
                o.DropoffSite.Latitude,
                o.DropoffSite.Longitude),
            o.Price,
            o.DeadlineAt,
            o.AcceptedAt,
            o.PickedUpAt,
            o.InTransitAt,
            o.CompletedAt,
            o.AssignedRiderId,
            db.Riders.Where(r => r.Id == o.AssignedRiderId).Select(r => (string?)r.PhoneNumber).FirstOrDefault(),
            db.Riders.Where(r => r.Id == o.AssignedRiderId).Select(r => (string?)r.DisplayName).FirstOrDefault(),
            db.Riders.Where(r => r.Id == o.AssignedRiderId).Select(r => (bool?)r.IsAvailable).FirstOrDefault(),
            o.Version,
            o.CreatedAt,
            o.UpdatedAt,
            db.Riders
                .Where(r => r.Id == o.AssignedRiderId
                    && r.LastLatitude != null
                    && r.LastLongitude != null
                    && r.LocationUpdatedAt != null)
                .Select(r => new TrackingPoint(
                    r.LastLatitude!.Value,
                    r.LastLongitude!.Value,
                    r.LocationUpdatedAt!.Value))
                .FirstOrDefault(),
            db.Offers
                .Where(f => f.OrderId == o.Id && f.Status == OfferStatus.Open)
                .OrderByDescending(f => f.CreatedAt)
                .ThenByDescending(f => f.Id)
                .Select(f => new AdminOpenOffer(f.Id, f.RiderId, f.CreatedAt, f.ExpiresAt))
                .FirstOrDefault()));
    }

    private async Task<int?> GetActiveRuleVersionAsync(DateTimeOffset utcNow, CancellationToken cancellationToken)
    {
        return await db.CancellationRules.AsNoTracking()
            .Where(r => r.EffectiveFrom <= utcNow)
            .OrderByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Version)
            .Select(r => (int?)r.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static CancellationRuleResponse ToResponse(CancellationRule rule, int? activeVersion)
    {
        return new CancellationRuleResponse(
            rule.Version,
            rule.EffectiveFrom,
            rule.CancellationFeePercentBeforePickup,
            rule.CancellationMinimumFeeNgn,
            rule.CancellationFeePercentAfterPickup,
            rule.CreatedAt,
            rule.CreatedBy,
            rule.Notes,
            rule.Version == activeVersion);
    }

    public async Task<AdminRiderPageResponse> GetRidersAsync(
        string? cursor,
        int limit,
        RiderApprovalStatus? status,
        string? phone,
        string? email,
        bool? isAvailable,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var normalizedPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

        var query = db.Riders.AsNoTracking().AsQueryable();

        if (cursor is not null)
        {
            if (!TryDecodeCursor(cursor, out var cursorAt, out var cursorId))
            {
                throw new BadRequestException("INVALID_CURSOR", "The cursor is not valid.");
            }

            query = query.Where(r => EF.Functions.LessThan(
                ValueTuple.Create(r.CreatedAt, r.Id),
                ValueTuple.Create(cursorAt, cursorId)));
        }

        if (status is not null)
        {
            query = query.Where(r => r.ApprovalStatus == status.Value);
        }

        if (normalizedPhone is not null)
        {
            query = query.Where(r => r.PhoneNumber == normalizedPhone);
        }

        if (normalizedEmail is not null)
        {
            query = query.Where(r => r.Email == normalizedEmail);
        }

        if (isAvailable is not null)
        {
            query = query.Where(r => r.IsAvailable == isAvailable.Value);
        }

        var rows = await ProjectRiders(query
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Take(limit + 1))
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        var items = hasMore ? rows.Take(limit).ToList() : rows;
        var nextCursor = hasMore
            ? EncodeCursor(items[^1].CreatedAt.UtcTicks, items[^1].Id)
            : null;

        var response = new AdminRiderPageResponse(items, nextCursor);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<AdminRiderResponse?> GetRiderAsync(Guid riderId, CancellationToken cancellationToken)
    {
        return await ProjectRiders(db.Riders.AsNoTracking().Where(r => r.Id == riderId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AdminRiderResponse> ApproveRiderAsync(Guid riderId, CancellationToken cancellationToken)
    {
        var rider = await db.Riders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == riderId, cancellationToken)
            ?? throw new NotFoundException("RIDER_NOT_FOUND", "The rider was not found.");

        await keycloak.SetUserEnabledAsync(rider.KeycloakUserId, true, cancellationToken);
        await keycloak.EnsureRealmRoleAsync(rider.KeycloakUserId, "rider", cancellationToken);

        var utcNow = timeProvider.GetUtcNow();
        var actor = user.UserName;
        string? auditAction = null;
        string? notificationEvent = null;
        object? auditDetails = null;

        try
        {
            await using var transaction = await db.Database
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

            if (rider.ApprovalStatus != RiderApprovalStatus.Approved)
            {
                var updated = await db.Riders
                    .Where(r => r.Id == riderId && r.ApprovalStatus != RiderApprovalStatus.Approved)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(r => r.ApprovalStatus, RiderApprovalStatus.Approved)
                        .SetProperty(r => r.ReviewedAt, utcNow)
                        .SetProperty(r => r.ReviewedBy, actor)
                        .SetProperty(r => r.RejectionReason, (string?)null)
                        .SetProperty(r => r.IsAvailable, true)
                        .SetProperty(r => r.UpdatedAt, utcNow), cancellationToken);

                if (updated > 0)
                {
                    auditAction = AuditActions.RiderApproved;
                    notificationEvent = "rider.approved";
                    auditDetails = new
                    {
                        FromStatus = rider.ApprovalStatus.ToString(),
                        ToStatus = RiderApprovalStatus.Approved.ToString()
                    };
                }
            }
            else if (!rider.IsAvailable)
            {
                var updated = await db.Riders
                    .Where(r => r.Id == riderId && !r.IsAvailable)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(r => r.IsAvailable, true)
                        .SetProperty(r => r.UpdatedAt, utcNow), cancellationToken);

                if (updated > 0)
                {
                    auditAction = AuditActions.RiderAvailabilityEnabled;
                    auditDetails = new
                    {
                        IsAvailable = true
                    };
                }
            }

            if (auditAction is not null)
            {
                db.AuditEvents.Add(auditWriter.Create(
                    AuditActorTypes.Admin,
                    auditAction,
                    AuditEntityTypes.Rider,
                    riderId.ToString(),
                    auditDetails!));

                if (notificationEvent is not null)
                {
                    db.OutboxMessages.Add(new OutboxMessage
                    {
                        Id = Guid.NewGuid(),
                        EventName = notificationEvent,
                        Payload = JsonSerializer.Serialize(new { RiderId = riderId }),
                        OccurredAt = utcNow
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            if (rider.ApprovalStatus != RiderApprovalStatus.Approved)
            {
                try
                {
                    await keycloak.SetUserEnabledAsync(rider.KeycloakUserId, false, CancellationToken.None);
                }
                catch (Exception compensationEx)
                {
                    logger.LogError(compensationEx, "Failed to compensate Keycloak after rider approval failure for {RiderId}.", riderId);
                }
            }

            logger.LogError(ex, "Failed to approve rider {RiderId} after Keycloak update.", riderId);
            throw;
        }

        return await GetRiderAsync(riderId, cancellationToken)
            ?? throw new NotFoundException("RIDER_NOT_FOUND", "The rider was not found.");
    }

    public async Task<AdminRiderResponse> RejectRiderAsync(
        Guid riderId,
        string? reason,
        CancellationToken cancellationToken)
    {
        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

        if (trimmedReason is null)
        {
            throw new BadRequestException("REJECTION_REASON_REQUIRED", "A rejection reason is required.");
        }

        var rider = await db.Riders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == riderId, cancellationToken)
            ?? throw new NotFoundException("RIDER_NOT_FOUND", "The rider was not found.");

        if (rider.ApprovalStatus == RiderApprovalStatus.Approved)
        {
            throw new ConflictException(
                "RIDER_APPROVAL_STATE_INVALID",
                "An approved rider cannot be rejected in this slice.");
        }

        await keycloak.SetUserEnabledAsync(rider.KeycloakUserId, false, cancellationToken);

        var utcNow = timeProvider.GetUtcNow();
        var actor = user.UserName;

        try
        {
            await using var transaction = await db.Database
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

            var updated = await db.Riders
                .Where(r => r.Id == riderId && r.ApprovalStatus == RiderApprovalStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(r => r.ApprovalStatus, RiderApprovalStatus.Rejected)
                    .SetProperty(r => r.ReviewedAt, utcNow)
                    .SetProperty(r => r.ReviewedBy, actor)
                    .SetProperty(r => r.RejectionReason, trimmedReason)
                    .SetProperty(r => r.IsAvailable, false)
                    .SetProperty(r => r.UpdatedAt, utcNow), cancellationToken);

            if (updated > 0)
            {
                db.AuditEvents.Add(auditWriter.Create(
                    AuditActorTypes.Admin,
                    AuditActions.RiderRejected,
                    AuditEntityTypes.Rider,
                    riderId.ToString(),
                    new
                    {
                        FromStatus = rider.ApprovalStatus.ToString(),
                        ToStatus = RiderApprovalStatus.Rejected.ToString(),
                        Reason = trimmedReason
                    }));

                db.OutboxMessages.Add(new OutboxMessage
                {
                    Id = Guid.NewGuid(),
                    EventName = "rider.rejected",
                    Payload = JsonSerializer.Serialize(new { RiderId = riderId, Reason = trimmedReason }),
                    OccurredAt = utcNow
                });

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            if (rider.ApprovalStatus == RiderApprovalStatus.Pending)
            {
                try
                {
                    await keycloak.SetUserEnabledAsync(rider.KeycloakUserId, true, CancellationToken.None);
                }
                catch (Exception compensationEx)
                {
                    logger.LogError(compensationEx, "Failed to compensate Keycloak after rider rejection failure for {RiderId}.", riderId);
                }
            }

            logger.LogError(ex, "Failed to reject rider {RiderId} after Keycloak update.", riderId);
            throw;
        }

        return await GetRiderAsync(riderId, cancellationToken)
            ?? throw new NotFoundException("RIDER_NOT_FOUND", "The rider was not found.");
    }

    public async Task<CancellationRulePageResponse> GetCancellationRulesAsync(
        string? cursor,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var utcNow = timeProvider.GetUtcNow();
        var activeVersion = await GetActiveRuleVersionAsync(utcNow, cancellationToken);
        var query = db.CancellationRules.AsNoTracking().AsQueryable();

        if (cursor is not null)
        {
            if (!TryDecodeRuleCursor(cursor, out var cursorAt, out var cursorVersion))
            {
                throw new BadRequestException("INVALID_CURSOR", "The cursor is not valid.");
            }

            query = query.Where(r => EF.Functions.LessThan(
                ValueTuple.Create(r.EffectiveFrom, r.Version),
                ValueTuple.Create(cursorAt, cursorVersion)));
        }

        var rules = await query
            .OrderByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Version)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        var hasMore = rules.Count > limit;
        var pageRules = hasMore ? rules.Take(limit).ToList() : rules;
        var items = pageRules.Select(r => ToResponse(r, activeVersion)).ToList();
        var nextCursor = hasMore
            ? EncodeRuleCursor(pageRules[^1].EffectiveFrom.UtcTicks, pageRules[^1].Version)
            : null;

        var response = new CancellationRulePageResponse(items, nextCursor);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<CancellationRuleResponse?> GetActiveCancellationRuleAsync(CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow();
        var rule = await db.CancellationRules.AsNoTracking()
            .Where(r => r.EffectiveFrom <= utcNow)
            .OrderByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Version)
            .FirstOrDefaultAsync(cancellationToken);

        return rule is null ? null : ToResponse(rule, rule.Version);
    }

    public async Task<CancellationRuleResponse?> GetCancellationRuleAsync(
        int version,
        CancellationToken cancellationToken)
    {
        var rule = await db.CancellationRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Version == version, cancellationToken);

        if (rule is null)
        {
            return null;
        }

        var activeVersion = await GetActiveRuleVersionAsync(timeProvider.GetUtcNow(), cancellationToken);
        return ToResponse(rule, activeVersion);
    }

    public async Task<CancellationRuleResponse> CreateCancellationRuleAsync(
        CreateCancellationRuleRequest request,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow();
        var effectiveFrom = request.EffectiveFrom!.Value.ToUniversalTime();

        if (effectiveFrom < utcNow)
        {
            throw new BadRequestException(
                "CANCELLATION_RULE_EFFECTIVE_TIME_INVALID",
                "The effective time must be now or in the future.");
        }

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

        var duplicateTime = await db.CancellationRules.AsNoTracking()
            .AnyAsync(r => r.EffectiveFrom == effectiveFrom, cancellationToken);

        if (duplicateTime)
        {
            throw new ConflictException(
                "CANCELLATION_RULE_EFFECTIVE_TIME_EXISTS",
                "A cancellation rule already uses that effective time.");
        }

        var rule = new CancellationRule
        {
            Version = 0,
            EffectiveFrom = effectiveFrom,
            CancellationFeePercentBeforePickup = request.CancellationFeePercentBeforePickup!.Value,
            CancellationMinimumFeeNgn = request.CancellationMinimumFeeNgn!.Value,
            CancellationFeePercentAfterPickup = request.CancellationFeePercentAfterPickup!.Value,
            CreatedAt = utcNow,
            CreatedBy = user.UserName,
            Notes = notes
        };

        db.CancellationRules.Add(rule);

        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);

            db.AuditEvents.Add(auditWriter.Create(
                AuditActorTypes.Admin,
                AuditActions.CancellationRuleCreated,
                AuditEntityTypes.CancellationRule,
                rule.Version.ToString(),
                new { rule.Version }));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: "23505",
                ConstraintName: AppDbContext.CancellationRuleEffectiveTimeIndexName
            })
        {
            db.ChangeTracker.Clear();
            throw new ConflictException(
                "CANCELLATION_RULE_EFFECTIVE_TIME_EXISTS",
                "A cancellation rule already uses that effective time.");
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }

        return ToResponse(rule, effectiveFrom <= utcNow ? rule.Version : null);
    }

    public async Task<AdminOrderPageResponse> GetOrdersAsync(
        string? cursor,
        int limit,
        OrderStatus? status,
        Guid? hospitalId,
        Guid? riderId,
        Priority? priority,
        SampleType? sampleType,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var query = db.Orders.AsNoTracking().AsQueryable();

        if (cursor is not null)
        {
            if (!TryDecodeCursor(cursor, out var cursorAt, out var cursorId))
            {
                throw new BadRequestException("INVALID_CURSOR", "The cursor is not valid.");
            }

            query = query.Where(o => EF.Functions.LessThan(
                ValueTuple.Create(o.CreatedAt, o.Id),
                ValueTuple.Create(cursorAt, cursorId)));
        }

        if (status is not null)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        if (hospitalId is not null)
        {
            query = query.Where(o => o.HospitalId == hospitalId.Value);
        }

        if (riderId is not null)
        {
            query = query.Where(o => o.AssignedRiderId == riderId);
        }

        if (priority is not null)
        {
            query = query.Where(o => o.Priority == priority.Value);
        }

        if (sampleType is not null)
        {
            query = query.Where(o => o.SampleType == sampleType.Value);
        }

        if (from is not null)
        {
            query = query.Where(o => o.CreatedAt >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(o => o.CreatedAt < to.Value);
        }

        var rows = await ProjectOrderList(query
                .OrderByDescending(o => o.CreatedAt)
                .ThenByDescending(o => o.Id)
                .Take(limit + 1))
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        var items = hasMore ? rows.Take(limit).ToList() : rows;
        var nextCursor = hasMore
            ? EncodeCursor(items[^1].CreatedAt.UtcTicks, items[^1].Id)
            : null;

        var response = new AdminOrderPageResponse(items, nextCursor);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<AdminOrderResponse?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        return await ProjectOrderDetail(db.Orders.AsNoTracking().Where(o => o.Id == orderId))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AdminOrderEventPageResponse> GetOrderEventsAsync(
        Guid orderId,
        string? cursor,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var orderExists = await db.Orders.AsNoTracking()
            .AnyAsync(o => o.Id == orderId, cancellationToken);

        if (!orderExists)
        {
            throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");
        }

        var query = db.OrderEvents.AsNoTracking().Where(e => e.OrderId == orderId);

        if (cursor is not null)
        {
            if (!TryDecodeCursor(cursor, out var cursorAt, out var cursorId))
            {
                throw new BadRequestException("INVALID_CURSOR", "The cursor is not valid.");
            }

            query = query.Where(e => EF.Functions.LessThan(
                ValueTuple.Create(e.CreatedAt, e.Id),
                ValueTuple.Create(cursorAt, cursorId)));
        }

        var rows = await query
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Take(limit + 1)
            .Select(e => new AdminOrderEventResponse(
                e.Id,
                e.CreatedAt,
                e.Actor,
                e.FromStatus,
                e.ToStatus,
                e.Fee,
                e.RuleVersion,
                e.Reason))
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        var items = hasMore ? rows.Take(limit).ToList() : rows;
        var nextCursor = hasMore
            ? EncodeCursor(items[^1].CreatedAt.UtcTicks, items[^1].Id)
            : null;

        var response = new AdminOrderEventPageResponse(items, nextCursor);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<AuditEventPageResponse> GetAuditEventsAsync(
        long? cursor,
        int limit,
        string? actorType,
        Guid? actorId,
        string? action,
        string? entityType,
        string? entityId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var query = db.AuditEvents.AsNoTracking().AsQueryable();

        if (cursor is not null)
        {
            query = query.Where(e => e.Id < cursor.Value);
        }

        if (actorType is not null)
        {
            query = query.Where(e => e.ActorType == actorType);
        }

        if (actorId is not null)
        {
            query = query.Where(e => e.ActorId == actorId);
        }

        if (action is not null)
        {
            query = query.Where(e => e.Action == action);
        }

        if (entityType is not null)
        {
            query = query.Where(e => e.EntityType == entityType);
        }

        if (entityId is not null)
        {
            query = query.Where(e => e.EntityId == entityId);
        }

        if (from is not null)
        {
            query = query.Where(e => e.OccurredAt >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(e => e.OccurredAt < to.Value);
        }

        var rows = await query
            .OrderByDescending(e => e.Id)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > limit;
        var pageRows = hasMore ? rows.Take(limit).ToList() : rows;
        var items = pageRows.Select(ToAuditResponse).ToList();
        var nextCursor = hasMore ? items[^1].Id : (long?)null;

        var response = new AuditEventPageResponse(items, nextCursor);
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    private static AuditEventResponse ToAuditResponse(AuditEvent e)
    {
        using var details = JsonDocument.Parse(e.Details);

        return new AuditEventResponse(
            e.Id,
            e.OccurredAt,
            e.ActorType,
            e.ActorId,
            e.ActorName,
            e.Action,
            e.EntityType,
            e.EntityId,
            e.CorrelationId,
            details.RootElement.Clone());
    }
}

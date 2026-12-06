using System.Data;
using Microsoft.EntityFrameworkCore;
using Pulse.Common;
using Pulse.Data;
using Pulse.Orders;

namespace Pulse.Dispatch;

public sealed class RiderService(
    AppDbContext db,
    TimeProvider timeProvider)
{
    private static readonly OrderStatus[] ActiveOrderStatuses =
    [
        OrderStatus.Accepted,
        OrderStatus.PickedUp,
        OrderStatus.InTransit,
        OrderStatus.CancelRequested,
        OrderStatus.SlaBreached
    ];

    private static readonly OrderStatus[] HistoryOrderStatuses =
    [
        OrderStatus.Delivered,
        OrderStatus.DeliveryFailed,
        OrderStatus.Cancelled
    ];

    public static void EnsureApproved(Rider rider)
    {
        if (rider.ApprovalStatus != Admin.RiderApprovalStatus.Approved)
        {
            throw new ForbiddenException("The rider account is not approved.");
        }
    }

    private async Task<Rider> GetRegisteredRiderAsync(Guid keycloakUserId, CancellationToken cancellationToken)
    {
        return await db.Riders
            .FirstOrDefaultAsync(r => r.KeycloakUserId == keycloakUserId, cancellationToken)
            ?? throw new ForbiddenException("The rider account is not registered.");
    }

    private async Task<Rider> GetApprovedRiderAsync(Guid keycloakUserId, CancellationToken cancellationToken)
    {
        var rider = await GetRegisteredRiderAsync(keycloakUserId, cancellationToken);
        EnsureApproved(rider);
        return rider;
    }

    private async Task<Guid> GetApprovedRiderIdAsync(Guid keycloakUserId, CancellationToken cancellationToken)
    {
        var rider = await db.Riders.AsNoTracking()
            .Where(r => r.KeycloakUserId == keycloakUserId)
            .Select(r => new { r.Id, r.ApprovalStatus })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ForbiddenException("The rider account is not registered.");

        if (rider.ApprovalStatus != Admin.RiderApprovalStatus.Approved)
        {
            throw new ForbiddenException("The rider account is not approved.");
        }

        return rider.Id;
    }

    public async Task<RiderResponse?> TryGetAsync(Guid keycloakUserId, CancellationToken cancellationToken)
    {
        return await db.Riders.AsNoTracking()
            .Where(r => r.KeycloakUserId == keycloakUserId)
            .Select(r => new RiderResponse(r.Id, r.DisplayName, r.PhoneNumber, r.IsAvailable, r.ApprovalStatus))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<RiderResponse> GetAsync(Guid keycloakUserId, CancellationToken cancellationToken)
    {
        return await TryGetAsync(keycloakUserId, cancellationToken)
            ?? throw new ForbiddenException("The rider account is not registered.");
    }

    public async Task<OrderPageResponse> GetHistoryPageAsync(
        Guid keycloakUserId,
        int page,
        int pageSize,
        OrderStatus? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var riderId = await GetApprovedRiderIdAsync(keycloakUserId, cancellationToken);

        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var query = db.Orders.AsNoTracking()
            .Where(o => o.AssignedRiderId == riderId && HistoryOrderStatuses.Contains(o.Status));

        if (status is not null)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        if (from is not null)
        {
            query = query.Where(o => o.CompletedAt >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(o => o.CompletedAt < to.Value);
        }


        var totalCount = await query.CountAsync(cancellationToken);
        var skip = (long)(page - 1) * pageSize;
        List<OrderResponse> items = [];

        if (skip <= int.MaxValue)
        {
            items = await query
                .OrderByDescending(o => o.CompletedAt)
                .ThenByDescending(o => o.Id)
                .Skip((int)skip)
                .Take(pageSize)
                .Select(OrderResponse.Projection)
                .ToListAsync(cancellationToken);
        }

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        var response = new OrderPageResponse(
            items,
            page,
            pageSize,
            totalCount,
            totalPages);

        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<RiderEarningsResponse> GetEarningsAsync(
        Guid keycloakUserId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var riderId = await GetApprovedRiderIdAsync(keycloakUserId, cancellationToken);

        var query = db.Orders.AsNoTracking()
            .Where(o => o.AssignedRiderId == riderId && o.Status == OrderStatus.Delivered);

        if (from is not null)
        {
            query = query.Where(o => o.CompletedAt >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(o => o.CompletedAt < to.Value);
        }

        var totals = await query
            .GroupBy(o => 1)
            .Select(g => new { Total = g.Sum(o => o.Price), Count = g.Count() })
            .FirstOrDefaultAsync(cancellationToken);

        return totals is null
            ? new RiderEarningsResponse(0m, 0, from, to)
            : new RiderEarningsResponse(totals.Total, totals.Count, from, to);
    }

    public async Task UpdateLocationAsync(
        Guid keycloakUserId,
        double latitude,
        double longitude,
        CancellationToken cancellationToken)
    {
        var rider = await GetApprovedRiderAsync(keycloakUserId, cancellationToken);
        var utcNow = timeProvider.GetUtcNow();

        var updated = await db.Riders
            .Where(r => r.Id == rider.Id
                && db.Orders.Any(o => o.AssignedRiderId == r.Id && ActiveOrderStatuses.Contains(o.Status)))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.LastLatitude, latitude)
                .SetProperty(r => r.LastLongitude, longitude)
                .SetProperty(r => r.LocationUpdatedAt, utcNow), cancellationToken);

        if (updated > 0)
        {
            return;
        }

        throw new ConflictException("NO_ACTIVE_ORDER", "The rider has no active order to track.");
    }

    public async Task SetAvailabilityAsync(Guid keycloakUserId, bool isAvailable, CancellationToken cancellationToken)
    {
        var rider = await GetApprovedRiderAsync(keycloakUserId, cancellationToken);

        if (rider.IsAvailable == isAvailable)
        {
            return;
        }

        rider.IsAvailable = isAvailable;
        rider.UpdatedAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }
}

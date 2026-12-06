using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pulse.Common;
using Pulse.Data;
using Pulse.Orders;

namespace Pulse.Dispatch;

public sealed class OfferService(
    AppDbContext db,
    OrdersService ordersService,
    TimeProvider timeProvider,
    ILogger<OfferService> logger)
{
    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static OfferResponse ToResponse(Offer offer, Order order) => new(
        offer.Id,
        offer.OrderId,
        offer.Status,
        order.Status,
        offer.ExpiresAt,
        offer.CreatedAt,
        offer.RespondedAt,
        new OfferOrderSummary(
            order.Priority,
            order.SampleType,
            new SiteSummary(
                order.PickupSite.Id,
                order.PickupSite.Name,
                order.PickupSite.Type,
                order.PickupSite.Address,
                order.PickupSite.Latitude,
                order.PickupSite.Longitude),
            new SiteSummary(
                order.DropoffSite.Id,
                order.DropoffSite.Name,
                order.DropoffSite.Type,
                order.DropoffSite.Address,
                order.DropoffSite.Latitude,
                order.DropoffSite.Longitude),
            order.Price,
            order.DeadlineAt));

    private IQueryable<Offer> OffersWithOrder()
    {
        return db.Offers
            .Include(o => o.Order).ThenInclude(o => o.PickupSite)
            .Include(o => o.Order).ThenInclude(o => o.DropoffSite);
    }

    private async Task<Rider> GetRiderAsync(Guid keycloakUserId, CancellationToken cancellationToken)
    {
        var rider = await db.Riders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.KeycloakUserId == keycloakUserId, cancellationToken)
            ?? throw new ForbiddenException("The rider account is not registered.");

        RiderService.EnsureApproved(rider);
        return rider;
    }

    private async Task<OfferResponse> ResolveAcceptConflictAsync(
        Guid offerId,
        Guid riderId,
        CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();

        var offer = await OffersWithOrder().AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken);

        if (offer is not null
            && offer.RiderId == riderId
            && offer.Status == OfferStatus.Accepted
            && offer.Order.Status == OrderStatus.Accepted
            && offer.Order.AssignedRiderId == riderId)
        {
            return ToResponse(offer, offer.Order);
        }

        throw new ConflictException("ORDER_ALREADY_TAKEN", "This order was already taken.");
    }

    private async Task<OfferResponse> ResolveDeclineConflictAsync(
        Guid offerId,
        Guid riderId,
        CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();

        var offer = await OffersWithOrder().AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == offerId && o.RiderId == riderId, cancellationToken);

        if (offer is not null && offer.Status == OfferStatus.Declined)
        {
            return ToResponse(offer, offer.Order);
        }

        throw new ConflictException("OFFER_NOT_OPEN", "This offer is no longer open.");
    }

    public async Task<OfferResponse> AcceptAsync(
        Guid keycloakUserId,
        string actor,
        Guid offerId,
        CancellationToken cancellationToken)
    {
        var rider = await GetRiderAsync(keycloakUserId, cancellationToken);
        var offer = await OffersWithOrder()
            .FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken);

        if (offer is null || offer.RiderId != rider.Id)
        {
            throw new NotFoundException("OFFER_NOT_FOUND", "The offer was not found.");
        }

        if (offer.Status == OfferStatus.Accepted)
        {
            if (offer.Order.AssignedRiderId != rider.Id)
            {
                logger.LogError(
                    "Offer {OfferId} is accepted but order {OrderId} is assigned to rider {AssignedRiderId} instead of {RiderId}.",
                    offer.Id,
                    offer.OrderId,
                    offer.Order.AssignedRiderId,
                    rider.Id);
                throw new ConflictException("ORDER_ALREADY_TAKEN", "This order is already accepted by another rider.");
            }

            return ToResponse(offer, offer.Order);
        }

        if (offer.Status != OfferStatus.Open)
        {
            throw new ConflictException("OFFER_NOT_OPEN", "This offer is no longer open.");
        }

        var utcNow = timeProvider.GetUtcNow();

        if (offer.ExpiresAt <= utcNow)
        {
            throw new ConflictException("OFFER_EXPIRED", "This offer has expired.");
        }

        var (order, alreadyAccepted) = await ordersService.AcceptAsync(
            offer.OrderId,
            rider.Id,
            actor,
            cancellationToken);

        if (alreadyAccepted)
        {
            if (offer.Status == OfferStatus.Accepted)
            {
                return ToResponse(offer, order);
            }

            logger.LogError(
                "Offer {OfferId} for order {OrderId} is still open while the order is already accepted by rider {RiderId}.",
                offer.Id,
                offer.OrderId,
                rider.Id);
            throw new ConflictException("ORDER_ALREADY_TAKEN", "This order is already accepted.");
        }

        offer.Status = OfferStatus.Accepted;
        offer.RespondedAt = utcNow;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await ResolveAcceptConflictAsync(offerId, rider.Id, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.ActiveOrderRiderIndexName })
        {
            db.ChangeTracker.Clear();
            throw new ConflictException("RIDER_BUSY", "You already have an active order.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.AcceptedOfferIndexName })
        {
            return await ResolveAcceptConflictAsync(offerId, rider.Id, cancellationToken);
        }

        return ToResponse(offer, order);
    }

    public async Task<OfferResponse> DeclineAsync(
        Guid keycloakUserId,
        Guid offerId,
        CancellationToken cancellationToken)
    {
        var rider = await GetRiderAsync(keycloakUserId, cancellationToken);
        var offer = await OffersWithOrder()
            .FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken);

        if (offer is null || offer.RiderId != rider.Id)
        {
            throw new NotFoundException("OFFER_NOT_FOUND", "The offer was not found.");
        }

        if (offer.Status == OfferStatus.Declined)
        {
            return ToResponse(offer, offer.Order);
        }

        if (offer.Status != OfferStatus.Open)
        {
            throw new ConflictException("OFFER_NOT_OPEN", "This offer is no longer open.");
        }

        if (offer.Order.Status != OrderStatus.Offered)
        {
            throw new ConflictException("OFFER_NOT_OPEN", "This offer is no longer open.");
        }

        var utcNow = timeProvider.GetUtcNow();

        if (offer.ExpiresAt <= utcNow)
        {
            throw new ConflictException("OFFER_EXPIRED", "This offer has expired.");
        }

        offer.Status = OfferStatus.Declined;
        offer.RespondedAt = utcNow;

        var payload = JsonSerializer.Serialize(new
        {
            OfferId = offer.Id,
            OrderId = offer.OrderId,
            RiderId = rider.Id,
            DeclinedAt = utcNow
        }, PayloadOptions);

        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventName = "offer.declined",
            OccurredAt = utcNow,
            Payload = payload
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await ResolveDeclineConflictAsync(offerId, rider.Id, cancellationToken);
        }

        return ToResponse(offer, offer.Order);
    }

    public async Task<OfferResponse?> GetCurrentAsync(
        Guid keycloakUserId,
        CancellationToken cancellationToken)
    {
        var rider = await GetRiderAsync(keycloakUserId, cancellationToken);
        var utcNow = timeProvider.GetUtcNow();

        var offers = await OffersWithOrder()
            .AsNoTracking()
            .Where(o => o.RiderId == rider.Id
                && o.Status == OfferStatus.Open
                && o.ExpiresAt > utcNow
                && o.Order.Status == OrderStatus.Offered)
            .OrderBy(o => o.ExpiresAt)
            .ThenBy(o => o.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

        if (offers.Count > 1)
        {
            logger.LogWarning("Rider {RiderId} has more than one open offer.", rider.Id);
        }

        var offer = offers.FirstOrDefault();

        return offer is null ? null : ToResponse(offer, offer.Order);
    }
}

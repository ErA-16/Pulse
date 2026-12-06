using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pulse.Data;
using Pulse.Orders;

namespace Pulse.Dispatch;

public sealed class DispatchService(
    AppDbContext db,
    IOptions<DispatchSettings> options,
    TimeProvider timeProvider,
    ILogger<DispatchService> logger)
{
    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var utcNow = timeProvider.GetUtcNow();

        await ExpireOffersAsync(utcNow, settings, cancellationToken);
        await CreateOffersAsync(utcNow, settings, cancellationToken);
    }

    private async Task ExpireOffersAsync(
        DateTimeOffset utcNow,
        DispatchSettings settings,
        CancellationToken cancellationToken)
    {
        var offerIds = await db.Offers.AsNoTracking()
            .Where(o => o.Status == OfferStatus.Open && o.ExpiresAt <= utcNow)
            .OrderBy(o => o.ExpiresAt)
            .ThenBy(o => o.Id)
            .Take(settings.BatchSize)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        foreach (var offerId in offerIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                var offer = await db.Offers
                    .FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken);

                if (offer is null || offer.Status != OfferStatus.Open || offer.ExpiresAt > utcNow)
                {
                    await transaction.CommitAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    continue;
                }

                offer.Status = OfferStatus.Expired;
                offer.RespondedAt = utcNow;

                var payload = JsonSerializer.Serialize(new
                {
                    OfferId = offer.Id,
                    OrderId = offer.OrderId,
                    RiderId = offer.RiderId,
                    ExpiredAt = utcNow
                }, PayloadOptions);

                db.OutboxMessages.Add(new OutboxMessage
                {
                    Id = Guid.NewGuid(),
                    EventName = "offer.expired",
                    OccurredAt = utcNow,
                    Payload = payload
                });

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                logger.LogInformation(
                    "Expired offer {OfferId} for order {OrderId} and rider {RiderId}.",
                    offer.Id,
                    offer.OrderId,
                    offer.RiderId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogDebug("Offer {OfferId} changed while it was being expired.", offerId);
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Could not expire offer {OfferId}.", offerId);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Unexpected error while expiring offer {OfferId}.", offerId);
            }
        }
    }

    private async Task CreateOffersAsync(
        DateTimeOffset utcNow,
        DispatchSettings settings,
        CancellationToken cancellationToken)
    {
        var reofferCutoff = utcNow.AddSeconds(-settings.ReofferDelaySeconds);

        var orderIds = await db.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.Pending
                || (o.Status == OrderStatus.Offered
                    && (o.LastDispatchAttemptAt == null || o.LastDispatchAttemptAt <= reofferCutoff)))
            .Where(o => !db.Offers.Any(of => of.OrderId == o.Id && of.Status == OfferStatus.Open))
            .OrderBy(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Take(settings.BatchSize)
            .Select(o => o.Id)
            .ToListAsync(cancellationToken);

        foreach (var orderId in orderIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                var order = await db.Orders
                    .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

                if (order is null
                    || (order.Status != OrderStatus.Pending && order.Status != OrderStatus.Offered))
                {
                    await transaction.CommitAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    continue;
                }

                var hasOpenOffer = await db.Offers
                    .AnyAsync(o => o.OrderId == order.Id && o.Status == OfferStatus.Open, cancellationToken);

                if (hasOpenOffer)
                {
                    await transaction.CommitAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    continue;
                }

                if (order.Status == OrderStatus.Offered
                    && order.LastDispatchAttemptAt is not null
                    && order.LastDispatchAttemptAt > reofferCutoff)
                {
                    await transaction.CommitAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    continue;
                }

                var rider = await db.Riders
                    .Where(r => r.IsAvailable)
                    .Where(r => !db.Offers.Any(o => o.RiderId == r.Id && o.Status == OfferStatus.Open))
                    .Where(r => !db.Orders.Any(o => o.AssignedRiderId == r.Id
                        && (o.Status == OrderStatus.Accepted
                            || o.Status == OrderStatus.PickedUp
                            || o.Status == OrderStatus.InTransit
                            || o.Status == OrderStatus.CancelRequested
                            || o.Status == OrderStatus.SlaBreached)))
                    .OrderBy(r => r.LastOfferedAt == null ? 0 : 1)
                    .ThenBy(r => r.LastOfferedAt)
                    .ThenBy(r => r.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (rider is null)
                {
                    await transaction.CommitAsync(cancellationToken);
                    db.ChangeTracker.Clear();
                    logger.LogDebug("No available rider for order {OrderId}.", order.Id);
                    continue;
                }

                var offer = new Offer
                {
                    Id = Guid.NewGuid(),
                    OrderId = order.Id,
                    RiderId = rider.Id,
                    Status = OfferStatus.Open,
                    ExpiresAt = utcNow.AddSeconds(settings.OfferExpirySeconds),
                    CreatedAt = utcNow
                };

                var wasPending = order.Status == OrderStatus.Pending;

                if (wasPending)
                {
                    order.Status = OrderStatus.Offered;
                    db.OrderEvents.Add(new OrderEvent
                    {
                        Id = Guid.NewGuid(),
                        OrderId = order.Id,
                        CreatedAt = utcNow,
                        Actor = "system",
                        FromStatus = OrderStatus.Pending,
                        ToStatus = OrderStatus.Offered
                    });
                }

                order.LastDispatchAttemptAt = utcNow;
                order.UpdatedAt = utcNow;
                rider.LastOfferedAt = utcNow;

                db.Offers.Add(offer);

                var offerPayload = JsonSerializer.Serialize(new
                {
                    OfferId = offer.Id,
                    OrderId = order.Id,
                    RiderId = rider.Id,
                    ExpiresAt = offer.ExpiresAt,
                    CreatedAt = offer.CreatedAt
                }, PayloadOptions);

                db.OutboxMessages.Add(new OutboxMessage
                {
                    Id = Guid.NewGuid(),
                    EventName = "offer.created",
                    OccurredAt = utcNow,
                    Payload = offerPayload
                });

                if (wasPending)
                {
                    var orderPayload = JsonSerializer.Serialize(new
                    {
                        OrderId = order.Id,
                        HospitalId = order.HospitalId,
                        RiderId = rider.Id,
                        OfferId = offer.Id,
                        Status = OrderStatus.Offered,
                        OfferedAt = utcNow
                    }, PayloadOptions);

                    db.OutboxMessages.Add(new OutboxMessage
                    {
                        Id = Guid.NewGuid(),
                        EventName = "order.offered",
                        OccurredAt = utcNow,
                        Payload = orderPayload
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                logger.LogInformation(
                    "Created offer {OfferId} for order {OrderId} and rider {RiderId} until {ExpiresAt}.",
                    offer.Id,
                    order.Id,
                    rider.Id,
                    offer.ExpiresAt);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogDebug("Order {OrderId} changed while an offer was being created.", orderId);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.OpenOfferOrderIndexName })
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogDebug("Order {OrderId} already has an open offer.", orderId);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.OpenOfferRiderIndexName })
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogDebug("Rider already has an open offer for order {OrderId}.", orderId);
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Could not create an offer for order {OrderId}.", orderId);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Unexpected error while creating an offer for order {OrderId}.", orderId);
            }
        }
    }
}

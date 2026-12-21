using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pulse.Common;
using Pulse.Data;
using Pulse.Demo;
using Pulse.Dispatch;

namespace Pulse.Orders;

public sealed class OrdersService(
    AppDbContext db,
    IOptions<DemoSimulationSettings> demoSimulationOptions,
    OfferClosure offerClosure,
    TimeProvider timeProvider)
{
    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static void EnsureSameRequest(Order existing, Guid pickupSiteId, Guid dropoffSiteId, Priority priority, SampleType sampleType)
    {
        if (existing.PickupSiteId != pickupSiteId
            || existing.DropoffSiteId != dropoffSiteId
            || existing.Priority != priority
            || existing.SampleType != sampleType)
        {
            throw new ConflictException("IDEMPOTENCY_KEY_REUSED", "This order was already submitted with different details. Refresh the page and try again.");
        }
    }

    private static bool IsAllowedStatusChange(OrderStatus fromStatus, OrderStatus toStatus)
    {
        return (fromStatus, toStatus) switch
        {
            (OrderStatus.Accepted, OrderStatus.PickedUp) => true,
            (OrderStatus.PickedUp, OrderStatus.InTransit) => true,
            (OrderStatus.InTransit, OrderStatus.Delivered) => true,
            (OrderStatus.PickedUp, OrderStatus.DeliveryFailed) => true,
            (OrderStatus.InTransit, OrderStatus.DeliveryFailed) => true,
            (OrderStatus.CancelRequested, OrderStatus.Cancelled) => true,
            _ => false
        };
    }

    private static string StatusEventName(OrderStatus status)
    {
        return status switch
        {
            OrderStatus.PickedUp => "order.picked_up",
            OrderStatus.InTransit => "order.in_transit",
            OrderStatus.Delivered => "order.delivered",
            OrderStatus.DeliveryFailed => "order.delivery_failed",
            OrderStatus.Cancelled => "order.cancelled",
            _ => throw new InvalidOperationException($"No rider event exists for status {status}.")
        };
    }

    private static bool CanReportTemperature(OrderStatus status)
    {
        return status is OrderStatus.PickedUp
            or OrderStatus.InTransit
            or OrderStatus.SlaBreached
            or OrderStatus.DeliveryFailed;
    }

    private static bool CanDecideSample(OrderStatus status)
    {
        return status is OrderStatus.PickedUp
            or OrderStatus.InTransit
            or OrderStatus.SlaBreached
            or OrderStatus.DeliveryFailed
            or OrderStatus.Delivered;
    }

    private async Task<CancellationRule> GetActiveRuleAsync(DateTimeOffset utcNow, CancellationToken cancellationToken)
    {
        return await db.CancellationRules.AsNoTracking()
            .Where(r => r.EffectiveFrom <= utcNow)
            .OrderByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Version)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ServiceUnavailableException("CANCELLATION_UNAVAILABLE", "No cancellation rule is currently active.");
    }

    private async Task<PricingRule> GetActivePricingRuleAsync(DateTimeOffset utcNow, CancellationToken cancellationToken)
    {
        return await db.PricingRules.AsNoTracking()
            .Where(r => r.EffectiveFrom <= utcNow)
            .OrderByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Version)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ServiceUnavailableException("PRICING_UNAVAILABLE", "No pricing rule is currently active.");
    }

    private async Task<PricingRule> GetPricingRuleForOrderAsync(Order order, CancellationToken cancellationToken)
    {
        if (order.PricingRuleVersion is not null)
        {
            return await db.PricingRules.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Version == order.PricingRuleVersion.Value, cancellationToken)
                ?? throw new ServiceUnavailableException("PRICING_UNAVAILABLE", "The pricing rule for this order was not found.");
        }

        return await GetActivePricingRuleAsync(timeProvider.GetUtcNow(), cancellationToken);
    }

    private async Task<CancelOrderResponse> GetStoredCancelResponseAsync(Order order, CancellationToken cancellationToken)
    {
        var cancelEvent = await db.OrderEvents.AsNoTracking()
            .Where(e => e.OrderId == order.Id
                && (e.ToStatus == OrderStatus.CancelRequested || e.ToStatus == OrderStatus.Cancelled)
                && e.Fee != null)
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cancelled order has no cancellation event.");

        return new CancelOrderResponse(
            order.Id,
            order.Status,
            cancelEvent.Fee!.Value,
            cancelEvent.RuleVersion,
            order.Version,
            order.UpdatedAt);
    }

    private async Task<(Site Pickup, Site Dropoff)> GetValidOrderSitesAsync(
        Guid hospitalId,
        Guid pickupSiteId,
        Guid dropoffSiteId,
        CancellationToken cancellationToken)
    {
        var sites = await db.Sites.AsNoTracking()
            .Where(s => s.Id == pickupSiteId || s.Id == dropoffSiteId)
            .ToListAsync(cancellationToken);

        var pickup = sites.FirstOrDefault(s => s.Id == pickupSiteId)
            ?? throw new RuleViolationException("PICKUP_SITE_NOT_FOUND", "The pickup site does not exist.");
        var dropoff = sites.FirstOrDefault(s => s.Id == dropoffSiteId)
            ?? throw new RuleViolationException("DROPOFF_SITE_NOT_FOUND", "The drop-off site does not exist.");

        if (pickup.Id == dropoff.Id)
        {
            throw new RuleViolationException("DELIVERY_SITES_IDENTICAL", "The pickup site and the drop-off site must be different.");
        }

        var hospitalSiteId = await db.Sites.AsNoTracking()
            .Where(s => s.HospitalId == hospitalId)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (hospitalSiteId is null)
        {
            throw new RuleViolationException("HOSPITAL_SITE_REQUIRED", "Save a hospital site before creating an order.");
        }

        var pickupIsHospitalSite = pickup.Id == hospitalSiteId.Value;
        var dropoffIsHospitalSite = dropoff.Id == hospitalSiteId.Value;

        if (!pickupIsHospitalSite && !dropoffIsHospitalSite)
        {
            throw new RuleViolationException("HOSPITAL_SITE_REQUIRED", "One side of the order must be the hospital's own site.");
        }

        var otherSite = pickupIsHospitalSite ? dropoff : pickup;

        if (otherSite.HospitalId is not null)
        {
            throw new RuleViolationException("SITE_NOT_ALLOWED", "The other site belongs to another hospital.");
        }

        return (pickup, dropoff);
    }

    public async Task<OrderQuoteResponse> QuoteAsync(
        Guid hospitalId,
        Guid pickupSiteId,
        Guid dropoffSiteId,
        CancellationToken cancellationToken)
    {
        var (pickup, dropoff) = await GetValidOrderSitesAsync(hospitalId, pickupSiteId, dropoffSiteId, cancellationToken);
        var pricingRule = await GetActivePricingRuleAsync(timeProvider.GetUtcNow(), cancellationToken);
        var settings = pricingRule.ToSettings();
        var distanceKm = OrderPricing.DistanceKm(pickup.Latitude, pickup.Longitude, dropoff.Latitude, dropoff.Longitude);
        var distanceFee = Math.Round(settings.FeePerKmNgn * (decimal)distanceKm, 2, MidpointRounding.AwayFromZero);
        var priorities = new[] { Priority.Routine, Priority.Urgent, Priority.Stat };

        var quotedOptions = priorities.Select(priority =>
        {
            if (!settings.Multipliers.TryGetValue(priority, out var multiplier))
            {
                throw new InvalidOperationException($"No price multiplier is set for {priority}.");
            }

            if (!settings.DeadlineMinutes.TryGetValue(priority, out var deadlineMinutes))
            {
                throw new InvalidOperationException($"No deadline is set for {priority}.");
            }

            return new OrderPriorityQuote(
                priority,
                multiplier,
                OrderPricing.PriceFor(distanceKm, priority, settings),
                deadlineMinutes);
        }).ToArray();

        return new OrderQuoteResponse(distanceKm, settings.BaseFeeNgn, distanceFee, quotedOptions);
    }

    public async Task<(Order Order, bool Created)> CreateAsync(
        Guid hospitalId,
        string actor,
        string idempotencyKey,
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var pickupSiteId = request.PickupSiteId!.Value;
        var dropoffSiteId = request.DropoffSiteId!.Value;
        var priority = request.Priority!.Value;
        var sampleType = request.SampleType!.Value;

        var existing = await db.Orders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.HospitalId == hospitalId && o.IdempotencyKey == idempotencyKey, cancellationToken);

        if (existing != null)
        {
            EnsureSameRequest(existing, pickupSiteId, dropoffSiteId, priority, sampleType);
            return (existing, false);
        }

        var (pickup, dropoff) = await GetValidOrderSitesAsync(hospitalId, pickupSiteId, dropoffSiteId, cancellationToken);

        var utcNow = timeProvider.GetUtcNow();
        var pricingRule = await GetActivePricingRuleAsync(utcNow, cancellationToken);
        var settings = pricingRule.ToSettings();
        var distanceKm = OrderPricing.DistanceKm(pickup.Latitude, pickup.Longitude, dropoff.Latitude, dropoff.Longitude);

        var order = new Order
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            IdempotencyKey = idempotencyKey,
            PickupSiteId = pickup.Id,
            DropoffSiteId = dropoff.Id,
            Priority = priority,
            SampleType = sampleType,
            Status = OrderStatus.Pending,
            PricingRuleVersion = pricingRule.Version,
            Price = OrderPricing.PriceFor(distanceKm, priority, settings),
            DeadlineAt = OrderPricing.DeadlineFor(priority, utcNow, settings),
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        var payload = JsonSerializer.Serialize(new
        {
            OrderId = order.Id,
            HospitalId = hospitalId,
            Status = order.Status,
            Priority = order.Priority,
            SampleType = order.SampleType,
            PickupSiteId = order.PickupSiteId,
            DropoffSiteId = order.DropoffSiteId,
            Price = order.Price,
            DeadlineAt = order.DeadlineAt,
            CreatedAt = order.CreatedAt
        }, PayloadOptions);

        db.Orders.Add(order);
        db.OrderEvents.Add(new OrderEvent
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            CreatedAt = utcNow,
            Actor = actor,
            ToStatus = OrderStatus.Pending
        });
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventName = "order.created",
            OccurredAt = utcNow,
            Payload = payload
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.IdempotencyIndexName })
        {
            db.ChangeTracker.Clear();

            var winner = await db.Orders.AsNoTracking()
                .FirstOrDefaultAsync(o => o.HospitalId == hospitalId && o.IdempotencyKey == idempotencyKey, cancellationToken);

            if (winner == null)
            {
                throw;
            }

            EnsureSameRequest(winner, pickupSiteId, dropoffSiteId, priority, sampleType);
            return (winner, false);
        }

        return (order, true);
    }

    public async Task<OrderResponse?> GetAsync(Guid hospitalId, Guid orderId, CancellationToken cancellationToken)
    {
        return await db.Orders.AsNoTracking()
            .Where(o => o.Id == orderId && o.HospitalId == hospitalId)
            .Select(OrderResponse.Projection)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<OrderPageResponse> GetPageAsync(
        Guid hospitalId,
        int page,
        int pageSize,
        OrderStatus? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database
            .BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        var query = db.Orders.AsNoTracking()
            .Where(o => o.HospitalId == hospitalId);

        if (status is not null)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        if (from is not null)
        {
            query = query.Where(o => o.CreatedAt >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(o => o.CreatedAt < to.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var skip = (long)(page - 1) * pageSize;
        List<OrderResponse> items = [];

        if (skip <= int.MaxValue)
        {
            items = await query
                .OrderByDescending(o => o.CreatedAt)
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

    public async Task<OrderTrackingResponse> GetTrackingAsync(
        Guid hospitalId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var tracking = await db.Orders.AsNoTracking()
            .Where(o => o.Id == orderId && o.HospitalId == hospitalId)
            .Select(o => new
            {
                o.Id,
                o.AssignedRiderId,
                o.Status,
                o.PickedUpAt,
                o.InTransitAt,
                o.CompletedAt,
                Location = db.Riders
                    .Where(r => r.Id == o.AssignedRiderId
                        && r.LastLatitude != null
                        && r.LastLongitude != null
                        && r.LocationUpdatedAt != null)
                    .Select(r => new TrackingPoint(
                        r.LastLatitude!.Value,
                        r.LastLongitude!.Value,
                        r.LocationUpdatedAt!.Value))
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (tracking is null)
        {
            throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");
        }

        string? simulatedFault = null;
        var demoSettings = demoSimulationOptions.Value;
        if (demoSettings.Enabled)
        {
            var scenario = DemoSimulationSettings.GetScenario(orderId, demoSettings);
            simulatedFault = DemoSimulationSettings.GetActiveFault(
                scenario,
                tracking.Status,
                tracking.PickedUpAt,
                tracking.InTransitAt,
                tracking.CompletedAt,
                timeProvider.GetUtcNow(),
                demoSettings);
        }

        return new OrderTrackingResponse(
            tracking.Id,
            tracking.AssignedRiderId,
            tracking.Location,
            simulatedFault);
    }

    public async Task<(Order Order, bool AlreadyAccepted)> AcceptAsync(
        Guid orderId,
        Guid riderId,
        string actor,
        CancellationToken cancellationToken)
    {
        var order = await db.Orders
            .Include(o => o.PickupSite)
            .Include(o => o.DropoffSite)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            ?? throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");

        if (order.Status == OrderStatus.Accepted && order.AssignedRiderId == riderId)
        {
            return (order, true);
        }

        if (order.Status != OrderStatus.Offered)
        {
            if (order.Status == OrderStatus.Accepted)
            {
                throw new ConflictException("ORDER_ALREADY_TAKEN", "This order was already taken.");
            }

            throw new ConflictException("ORDER_NOT_ACCEPTABLE", "This order can no longer be accepted.");
        }

        if (order.AssignedRiderId is not null)
        {
            throw new ConflictException("ORDER_ALREADY_TAKEN", "This order was already taken.");
        }

        var utcNow = timeProvider.GetUtcNow();

        order.Status = OrderStatus.Accepted;
        order.AcceptedAt = utcNow;
        order.AssignedRiderId = riderId;
        order.UpdatedAt = utcNow;

        db.OrderEvents.Add(new OrderEvent
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            CreatedAt = utcNow,
            Actor = actor,
            FromStatus = OrderStatus.Offered,
            ToStatus = OrderStatus.Accepted
        });

        var payload = JsonSerializer.Serialize(new
        {
            OrderId = order.Id,
            HospitalId = order.HospitalId,
            RiderId = riderId,
            Status = order.Status,
            AcceptedAt = utcNow
        }, PayloadOptions);

        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventName = "order.accepted",
            OccurredAt = utcNow,
            Payload = payload
        });

        return (order, false);
    }

    public async Task<OrderResponse> UpdateStatusAsync(
        Guid riderId,
        string actor,
        Guid orderId,
        UpdateOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        var rider = await db.Riders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == riderId, cancellationToken)
            ?? throw new ForbiddenException("The rider account is not registered.");
        Dispatch.RiderService.EnsureApproved(rider);

        var targetStatus = request.Status
            ?? throw new BadRequestException("ORDER_STATUS_REQUIRED", "The target status is required.");

        if (targetStatus is not (OrderStatus.PickedUp
            or OrderStatus.InTransit
            or OrderStatus.Delivered
            or OrderStatus.DeliveryFailed
            or OrderStatus.Cancelled))
        {
            throw new BadRequestException(
                "ORDER_STATUS_NOT_SUPPORTED",
                "The rider can only set picked_up, in_transit, delivered, delivery_failed, or cancelled.");
        }

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();

        if (targetStatus == OrderStatus.DeliveryFailed && reason is null)
        {
            throw new BadRequestException(
                "DELIVERY_FAILED_REASON_REQUIRED",
                "A reason is required when delivery fails.");
        }

        if (targetStatus != OrderStatus.DeliveryFailed)
        {
            reason = null;
        }

        for (var attempt = 0; ; attempt++)
        {
            var order = await db.Orders
                .Include(o => o.PickupSite)
                .Include(o => o.DropoffSite)
                .Include(o => o.AssignedRider)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.AssignedRiderId == rider.Id, cancellationToken)
                ?? throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");

            if (order.Status == targetStatus)
            {
                return OrderResponse.From(order);
            }

            if (!IsAllowedStatusChange(order.Status, targetStatus))
            {
                throw new ConflictException(
                    "ORDER_STATUS_INVALID",
                    $"The order cannot move from {order.Status} to {targetStatus}.");
            }

            var fromStatus = order.Status;
            var utcNow = timeProvider.GetUtcNow();

            order.Status = targetStatus;

            switch (targetStatus)
            {
                case OrderStatus.PickedUp:
                    order.PickedUpAt = utcNow;
                    break;
                case OrderStatus.InTransit:
                    order.InTransitAt = utcNow;
                    break;
                case OrderStatus.Delivered:
                case OrderStatus.DeliveryFailed:
                case OrderStatus.Cancelled:
                    order.CompletedAt = utcNow;
                    break;
            }

            order.UpdatedAt = utcNow;

            db.OrderEvents.Add(new OrderEvent
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                CreatedAt = utcNow,
                Actor = actor,
                FromStatus = fromStatus,
                ToStatus = targetStatus,
                Reason = reason
            });

            if (targetStatus == OrderStatus.DeliveryFailed)
            {
                var trackedRider = await db.Riders
                    .FirstOrDefaultAsync(r => r.Id == rider.Id, cancellationToken)
                    ?? throw new ForbiddenException("The rider account is not registered.");

                if (trackedRider.IsAvailable)
                {
                    trackedRider.IsAvailable = false;
                    trackedRider.UpdatedAt = utcNow;
                }
            }

            var payload = targetStatus == OrderStatus.Cancelled
                ? JsonSerializer.Serialize(new
                {
                    OrderId = order.Id,
                    HospitalId = order.HospitalId,
                    RiderId = rider.Id,
                    Status = targetStatus,
                    Fee = (decimal?)null,
                    RuleVersion = (int?)null,
                    CancelledAt = utcNow
                }, PayloadOptions)
                : JsonSerializer.Serialize(new
                {
                    OrderId = order.Id,
                    HospitalId = order.HospitalId,
                    RiderId = rider.Id,
                    Status = targetStatus,
                    Reason = reason,
                    ChangedAt = utcNow
                }, PayloadOptions);

            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = Guid.NewGuid(),
                EventName = StatusEventName(targetStatus),
                OccurredAt = utcNow,
                Payload = payload
            });

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();

                if (attempt == 0)
                {
                    continue;
                }

                throw new ConflictException(
                    "ORDER_STATUS_CONFLICT",
                    "The order changed while it was being updated. Reload and try again.");
            }

            return OrderResponse.From(order);
        }
    }

    public async Task<OrderResponse> ReportTemperatureAsync(
        Guid riderId,
        Guid orderId,
        ReportTemperatureRequest request,
        CancellationToken cancellationToken)
    {
        var rider = await db.Riders.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == riderId, cancellationToken)
            ?? throw new ForbiddenException("The rider account is not registered.");
        Dispatch.RiderService.EnsureApproved(rider);

        var temperatureC = request.TemperatureC;
        var readingId = request.ReadingId?.Trim();

        if (string.IsNullOrEmpty(readingId))
        {
            throw new BadRequestException("READING_ID_REQUIRED", "The reading id is required.");
        }

        if (readingId.Length > 128)
        {
            throw new BadRequestException("READING_ID_TOO_LONG", "The reading id must be 128 characters or fewer.");
        }

        for (var attempt = 0; ; attempt++)
        {
            var order = await db.Orders
                .Include(o => o.PickupSite)
                .Include(o => o.DropoffSite)
                .Include(o => o.AssignedRider)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.AssignedRiderId == rider.Id, cancellationToken)
                ?? throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");

            if (!CanReportTemperature(order.Status))
            {
                throw new ConflictException("TEMPERATURE_NOT_ALLOWED", "Temperature can only be reported while the sample is in transit.");
            }

            var pricingRule = await GetPricingRuleForOrderAsync(order, cancellationToken);
            var settings = pricingRule.ToSettings();
            var readingIsOutOfRange = temperatureC < settings.TemperatureMinC || temperatureC > settings.TemperatureMaxC;
            var transitionedToFlagged = readingIsOutOfRange && !order.IsFlagged;
            var utcNow = timeProvider.GetUtcNow();

            var reading = new TemperatureReading
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                RiderId = rider.Id,
                TemperatureC = temperatureC,
                IsFlagged = readingIsOutOfRange,
                RecordedAt = utcNow,
                ReadingId = readingId
            };
            db.TemperatureReadings.Add(reading);

            order.LatestTemperatureC = temperatureC;
            if (readingIsOutOfRange)
            {
                order.IsFlagged = true;
                order.FlaggedAt ??= utcNow;
            }
            order.UpdatedAt = utcNow;

            if (transitionedToFlagged)
            {
                var payload = JsonSerializer.Serialize(new
                {
                    OrderId = order.Id,
                    HospitalId = order.HospitalId,
                    TemperatureC = temperatureC,
                    FlaggedAt = utcNow
                }, PayloadOptions);

                db.OutboxMessages.Add(new OutboxMessage
                {
                    Id = Guid.NewGuid(),
                    EventName = "order.sample_flagged",
                    OccurredAt = utcNow,
                    Payload = payload
                });
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505", ConstraintName: AppDbContext.TemperatureReadingIndexName })
            {
                db.ChangeTracker.Clear();

                var existingReading = await db.TemperatureReadings.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.ReadingId == readingId, cancellationToken);

                if (existingReading is null
                    || existingReading.OrderId != orderId
                    || existingReading.RiderId != rider.Id
                    || existingReading.TemperatureC != temperatureC)
                {
                    throw new ConflictException(
                        "READING_ID_REUSED",
                        "This reading id was already used for a different temperature reading.");
                }

                var winner = await db.Orders
                    .Include(o => o.PickupSite)
                    .Include(o => o.DropoffSite)
                    .Include(o => o.AssignedRider)
                    .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
                    ?? throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");

                return OrderResponse.From(winner);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();

                if (attempt == 0)
                {
                    continue;
                }

                throw new ConflictException("ORDER_TEMPERATURE_CONFLICT", "The order changed while it was being updated. Reload and try again.");
            }

            return OrderResponse.From(order);
        }
    }

    public async Task<OrderResponse> DecideSampleAsync(
        Guid hospitalId,
        string actor,
        Guid orderId,
        DecideSampleRequest request,
        CancellationToken cancellationToken)
    {
        var decision = request.Decision
            ?? throw new BadRequestException("SAMPLE_DECISION_REQUIRED", "The sample decision is required.");

        if (decision is not (SampleDecision.Accepted or SampleDecision.Rejected))
        {
            throw new BadRequestException("SAMPLE_DECISION_INVALID", "The decision must be accepted or rejected.");
        }

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();

        if (decision == SampleDecision.Rejected && reason is null)
        {
            throw new BadRequestException("REJECT_REASON_REQUIRED", "A reason is required when rejecting a sample.");
        }

        if (decision == SampleDecision.Accepted)
        {
            reason = null;
        }

        for (var attempt = 0; ; attempt++)
        {
            var order = await db.Orders
                .Include(o => o.PickupSite)
                .Include(o => o.DropoffSite)
                .Include(o => o.AssignedRider)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.HospitalId == hospitalId, cancellationToken)
                ?? throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");

            if (order.SampleDecision == decision)
            {
                return OrderResponse.From(order);
            }

            if (order.SampleDecision != SampleDecision.Pending)
            {
                throw new ConflictException("SAMPLE_DECISION_ALREADY_MADE", "A decision has already been made for this sample.");
            }

            if (!order.IsFlagged)
            {
                throw new ConflictException("SAMPLE_NOT_FLAGGED", "A decision can only be made for a flagged sample.");
            }

            if (!CanDecideSample(order.Status))
            {
                throw new ConflictException("SAMPLE_DECISION_NOT_ALLOWED", "A sample decision cannot be made at this stage.");
            }

            var utcNow = timeProvider.GetUtcNow();
            order.SampleDecision = decision;
            order.SampleDecisionAt = utcNow;
            order.SampleDecisionReason = reason;
            order.UpdatedAt = utcNow;

            var payload = JsonSerializer.Serialize(new
            {
                OrderId = order.Id,
                HospitalId = hospitalId,
                Decision = decision,
                Reason = reason,
                DecidedAt = utcNow
            }, PayloadOptions);

            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = Guid.NewGuid(),
                EventName = decision == SampleDecision.Accepted ? "sample.accepted" : "sample.rejected",
                OccurredAt = utcNow,
                Payload = payload
            });

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();

                if (attempt == 0)
                {
                    continue;
                }

                throw new ConflictException("SAMPLE_DECISION_CONFLICT", "The order changed while it was being updated. Reload and try again.");
            }

            return OrderResponse.From(order);
        }
    }

    public async Task<CancelOrderResponse> CancelAsync(
        Guid hospitalId,
        string actor,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var order = await db.Orders
                .Include(o => o.PickupSite)
                .Include(o => o.DropoffSite)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.HospitalId == hospitalId, cancellationToken)
                ?? throw new NotFoundException("ORDER_NOT_FOUND", "The order was not found.");

            var fromStatus = order.Status;
            var utcNow = timeProvider.GetUtcNow();
            decimal fee;
            int? ruleVersion;
            OrderStatus toStatus;
            string eventName;

            switch (fromStatus)
            {
                case OrderStatus.Pending:
                case OrderStatus.Offered:
                    fee = 0;
                    ruleVersion = null;
                    toStatus = OrderStatus.Cancelled;
                    eventName = "order.cancelled";
                    break;
                case OrderStatus.Accepted:
                {
                    var rule = await GetActiveRuleAsync(utcNow, cancellationToken);
                    fee = OrderPricing.CancellationFeeBeforePickup(order.Price, rule);
                    ruleVersion = rule.Version;
                    toStatus = OrderStatus.Cancelled;
                    eventName = "order.cancelled";
                    break;
                }
                case OrderStatus.PickedUp:
                case OrderStatus.InTransit:
                {
                    var rule = await GetActiveRuleAsync(utcNow, cancellationToken);
                    var pricingRule = await GetPricingRuleForOrderAsync(order, cancellationToken);
                    var distanceKm = OrderPricing.DistanceKm(
                        order.PickupSite.Latitude,
                        order.PickupSite.Longitude,
                        order.DropoffSite.Latitude,
                        order.DropoffSite.Longitude);
                    fee = OrderPricing.CancellationFeeAfterPickup(order.Price, distanceKm, rule, pricingRule.ToSettings());
                    ruleVersion = rule.Version;
                    toStatus = OrderStatus.CancelRequested;
                    eventName = "order.cancel_requested";
                    break;
                }
                case OrderStatus.CancelRequested:
                case OrderStatus.Cancelled:
                    return await GetStoredCancelResponseAsync(order, cancellationToken);
                default:
                    throw new ConflictException("ORDER_CANNOT_BE_CANCELLED", "This order can no longer be cancelled.");
            }

            await offerClosure.CloseOpenOffersAsync(order.Id, utcNow, cancellationToken);

            order.Status = toStatus;
            if (toStatus == OrderStatus.Cancelled)
            {
                order.CompletedAt = utcNow;
            }

            order.UpdatedAt = utcNow;

            db.OrderEvents.Add(new OrderEvent
            {
                Id = Guid.NewGuid(),
                OrderId = order.Id,
                CreatedAt = utcNow,
                Actor = actor,
                FromStatus = fromStatus,
                ToStatus = toStatus,
                Fee = fee,
                RuleVersion = ruleVersion
            });

            var payload = JsonSerializer.Serialize(new
            {
                OrderId = order.Id,
                HospitalId = hospitalId,
                Status = toStatus,
                Fee = fee,
                RuleVersion = ruleVersion,
                CancelledAt = utcNow
            }, PayloadOptions);

            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = Guid.NewGuid(),
                EventName = eventName,
                OccurredAt = utcNow,
                Payload = payload
            });

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();

                if (attempt == 0)
                {
                    continue;
                }

                throw new ConflictException("ORDER_CANNOT_BE_CANCELLED", "The order changed while it was being cancelled. Reload and try again.");
            }

            return new CancelOrderResponse(
                order.Id,
                order.Status,
                fee,
                ruleVersion,
                order.Version,
                order.UpdatedAt);
        }
    }
}
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulse.Common;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Orders;

namespace Pulse.Demo;

public sealed class DemoRiderSimulationWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<DemoSimulationSettings> options,
    IOptions<DemoSettings> demoOptions,
    TimeProvider timeProvider,
    ILogger<DemoRiderSimulationWorker> logger) : BackgroundService
{
    private bool _missingRidersLogged;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.Enabled)
        {
            logger.LogInformation("Demo rider simulation is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.PollIntervalSeconds), timeProvider);

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunOnceAsync(stoppingToken);

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    return;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var demoEmails = demoOptions.Value.Riders
                .Select(r => r.Email.Trim().ToLowerInvariant())
                .Where(e => e.Length > 0)
                .ToHashSet(StringComparer.Ordinal);

            if (demoEmails.Count == 0)
            {
                return;
            }

            var settings = options.Value;
            var utcNow = timeProvider.GetUtcNow();

            var demoRiders = await LoadDemoRidersAsync(demoEmails, cancellationToken);
            if (demoRiders.Count == 0)
            {
                if (!_missingRidersLogged)
                {
                    logger.LogWarning(
                        "Demo rider simulation found none of the {ConfiguredCount} configured demo riders. Open offers will not be accepted.",
                        demoEmails.Count);
                    _missingRidersLogged = true;
                }

                return;
            }

            _missingRidersLogged = false;
            await AcceptOffersAsync(demoRiders, settings, utcNow, cancellationToken);
            await AdvanceOrdersAsync(demoRiders, settings, utcNow, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Demo rider simulation cycle failed.");
        }
    }

    private async Task<List<DemoRider>> LoadDemoRidersAsync(HashSet<string> demoEmails, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await db.Riders.AsNoTracking()
            .Where(r => r.Email != null && demoEmails.Contains(r.Email))
            .Select(r => new DemoRider(r.Id, r.Email!))
            .ToListAsync(cancellationToken);
    }

    private async Task AcceptOffersAsync(
        List<DemoRider> demoRiders,
        DemoSimulationSettings settings,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var riderMap = demoRiders.ToDictionary(r => r.Id);
        var riderIds = riderMap.Keys.ToArray();
        var acceptCutoff = utcNow.AddSeconds(-settings.AcceptDelaySeconds);

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var offers = await db.Offers.AsNoTracking()
            .Where(o => o.Status == OfferStatus.Open
                && riderIds.Contains(o.RiderId)
                && o.ExpiresAt > utcNow
                && o.CreatedAt <= acceptCutoff
                && db.Orders.Any(ord => ord.Id == o.OrderId && ord.Status == OrderStatus.Offered))
            .OrderBy(o => o.CreatedAt)
            .ThenBy(o => o.Id)
            .Take(settings.BatchSize)
            .Select(o => new { o.Id, o.RiderId })
            .ToListAsync(cancellationToken);

        foreach (var offer in offers)
        {
            if (!riderMap.TryGetValue(offer.RiderId, out var rider))
            {
                continue;
            }

            try
            {
                using var itemScope = scopeFactory.CreateScope();
                var offerService = itemScope.ServiceProvider.GetRequiredService<OfferService>();
                await offerService.AcceptAsync(rider.Id, "simulation", offer.Id, cancellationToken);
                logger.LogInformation("Demo rider simulation accepted offer {OfferId}.", offer.Id);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (NotFoundException)
            {
            }
            catch (ConflictException)
            {
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Demo rider simulation could not accept offer {OfferId}.", offer.Id);
            }
        }
    }

    private async Task AdvanceOrdersAsync(
        List<DemoRider> demoRiders,
        DemoSimulationSettings settings,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var riderMap = demoRiders.ToDictionary(r => r.Id);
        var riderIds = riderMap.Keys.ToArray();

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.AssignedRiderId != null
                && riderIds.Contains(o.AssignedRiderId.Value)
                && (o.Status == OrderStatus.Accepted
                    || o.Status == OrderStatus.PickedUp
                    || o.Status == OrderStatus.InTransit))
            .OrderBy(o => o.UpdatedAt)
            .ThenBy(o => o.Id)
            .Take(settings.BatchSize)
            .Select(o => new SimulationOrder(
                o.Id,
                o.AssignedRiderId!.Value,
                o.Status,
                o.AcceptedAt,
                o.PickedUpAt,
                o.InTransitAt,
                o.PickupSite.Latitude,
                o.PickupSite.Longitude,
                o.DropoffSite.Latitude,
                o.DropoffSite.Longitude))
            .ToListAsync(cancellationToken);

        foreach (var order in orders)
        {
            if (!riderMap.TryGetValue(order.RiderId, out var rider))
            {
                continue;
            }

            try
            {
                await AdvanceOrderAsync(order, rider, settings, utcNow, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (NotFoundException)
            {
            }
            catch (ConflictException)
            {
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Demo rider simulation could not advance order {OrderId}.", order.Id);
            }
        }
    }

    private async Task AdvanceOrderAsync(
        SimulationOrder order,
        DemoRider rider,
        DemoSimulationSettings settings,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        switch (order.Status)
        {
            case OrderStatus.Accepted:
                await UpdateLocationAsync(rider.Id, order.PickupLatitude, order.PickupLongitude, cancellationToken);
                if (order.AcceptedAt is not null
                    && utcNow >= order.AcceptedAt.Value.AddSeconds(settings.PickupDelaySeconds))
                {
                    await UpdateStatusAsync(rider.Id, order.Id, OrderStatus.PickedUp, cancellationToken);
                }
                break;

            case OrderStatus.PickedUp:
                await UpdateLocationAsync(rider.Id, order.PickupLatitude, order.PickupLongitude, cancellationToken);
                if (order.PickedUpAt is not null
                    && utcNow >= order.PickedUpAt.Value.AddSeconds(settings.InTransitDelaySeconds))
                {
                    await ReportTemperatureAsync(rider.Id, order.Id, GetDemoTemperature(order.Id), $"demo-{order.Id:N}", cancellationToken);
                    await UpdateStatusAsync(rider.Id, order.Id, OrderStatus.InTransit, cancellationToken);
                }
                break;

            case OrderStatus.InTransit:
                if (order.InTransitAt is null)
                {
                    return;
                }

                var (latitude, longitude) = Interpolate(order, settings, utcNow);
                await UpdateLocationAsync(rider.Id, latitude, longitude, cancellationToken);

                if (utcNow >= order.InTransitAt.Value.AddSeconds(settings.DeliveredDelaySeconds))
                {
                    await UpdateLocationAsync(rider.Id, order.DropoffLatitude, order.DropoffLongitude, cancellationToken);
                    await UpdateStatusAsync(rider.Id, order.Id, OrderStatus.Delivered, cancellationToken);
                }
                break;
        }
    }

    private static (double Latitude, double Longitude) Interpolate(
        SimulationOrder order,
        DemoSimulationSettings settings,
        DateTimeOffset utcNow)
    {
        var elapsed = (utcNow - order.InTransitAt!.Value).TotalSeconds;
        var fraction = Math.Clamp(elapsed / settings.DeliveredDelaySeconds, 0d, 1d);
        var latitude = order.PickupLatitude + (order.DropoffLatitude - order.PickupLatitude) * fraction;
        var longitude = order.PickupLongitude + (order.DropoffLongitude - order.PickupLongitude) * fraction;
        return (latitude, longitude);
    }

    private async Task UpdateLocationAsync(Guid riderId, double latitude, double longitude, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var riders = scope.ServiceProvider.GetRequiredService<RiderService>();
            await riders.UpdateLocationAsync(riderId, latitude, longitude, cancellationToken);
        }
        catch (ConflictException)
        {
        }
        catch (ForbiddenException)
        {
        }
    }

    private async Task ReportTemperatureAsync(
        Guid riderId,
        Guid orderId,
        decimal temperatureC,
        string readingId,
        CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var orders = scope.ServiceProvider.GetRequiredService<OrdersService>();
        await orders.ReportTemperatureAsync(
            riderId,
            orderId,
            new ReportTemperatureRequest(temperatureC, readingId),
            cancellationToken);
    }

    private static decimal GetDemoTemperature(Guid orderId)
    {
        return orderId.ToString("N")[0] % 5 == 0 ? 9.4m : 4.5m;
    }

    private async Task UpdateStatusAsync(Guid riderId, Guid orderId, OrderStatus status, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var orders = scope.ServiceProvider.GetRequiredService<OrdersService>();
        await orders.UpdateStatusAsync(
            riderId,
            "simulation",
            orderId,
            new UpdateOrderStatusRequest(status, null),
            cancellationToken);
    }


    private sealed record DemoRider(Guid Id, string Email);

    private sealed record SimulationOrder(
        Guid Id,
        Guid RiderId,
        OrderStatus Status,
        DateTimeOffset? AcceptedAt,
        DateTimeOffset? PickedUpAt,
        DateTimeOffset? InTransitAt,
        double PickupLatitude,
        double PickupLongitude,
        double DropoffLatitude,
        double DropoffLongitude);
}

using Microsoft.EntityFrameworkCore;
using Pulse.Data;

namespace Pulse.Dispatch;

public sealed class OfferClosure(AppDbContext db)
{
    public async Task CloseOpenOffersAsync(
        Guid orderId,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var offers = await db.Offers
            .Where(o => o.OrderId == orderId && o.Status == OfferStatus.Open)
            .ToListAsync(cancellationToken);

        foreach (var offer in offers)
        {
            offer.Status = OfferStatus.Cancelled;
            offer.RespondedAt = utcNow;
        }
    }
}

using System.Security.Cryptography;
using System.Text;
using Pulse.Admin;
using Pulse.Auth;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Notifications;
using Pulse.Orders;

namespace Pulse.Tests.Support;

public static class TestData
{
    public static async Task<Hospital> SeedHospitalAsync(
        AppDbContext db,
        Guid? id = null,
        string email = "owner@hospital.test",
        string name = "Test Hospital",
        DateTimeOffset? now = null)
    {
        var utcNow = now ?? DateTimeOffset.UtcNow;
        var hospital = new Hospital
        {
            Id = id ?? Guid.NewGuid(),
            Name = name,
            OwnerEmail = email,
            CreatedAt = utcNow
        };

        db.Hospitals.Add(hospital);
        await db.SaveChangesAsync();
        return hospital;
    }

    public static async Task<Site> SeedSiteAsync(
        AppDbContext db,
        Guid? hospitalId,
        Guid? id = null,
        string name = "Main Site",
        string address = "1 Test Street",
        double latitude = 6.5,
        double longitude = 3.4,
        SiteType type = SiteType.Hospital,
        DateTimeOffset? locationChangedAt = null)
    {
        var site = new Site
        {
            Id = id ?? Guid.NewGuid(),
            HospitalId = hospitalId,
            Name = name,
            Type = type,
            Address = address,
            Latitude = latitude,
            Longitude = longitude,
            LocationChangedAt = locationChangedAt ?? (hospitalId is null ? null : DateTimeOffset.UtcNow)
        };

        db.Sites.Add(site);
        await db.SaveChangesAsync();
        return site;
    }

    public static async Task<Rider> SeedRiderAsync(
        AppDbContext db,
        Guid pulseUserId,
        Guid? id = null,
        string email = "rider@test.local",
        string? displayName = null,
        string phoneNumber = "08000000003",
        RiderApprovalStatus approvalStatus = RiderApprovalStatus.Approved,
        bool isAvailable = false,
        string? rejectionReason = null,
        DateTimeOffset? now = null)
    {
        var utcNow = now ?? DateTimeOffset.UtcNow;
        var isReviewed = approvalStatus != RiderApprovalStatus.Pending;
        var rider = new Rider
        {
            Id = id ?? pulseUserId,
            Auth0UserId = $"auth0|{pulseUserId:N}",
            Email = email,
            DisplayName = displayName,
            PhoneNumber = phoneNumber,
            ApprovalStatus = approvalStatus,
            ReviewedAt = isReviewed ? utcNow : null,
            ReviewedBy = isReviewed ? "test-admin" : null,
            RejectionReason = approvalStatus == RiderApprovalStatus.Rejected ? (rejectionReason ?? "Rejected") : null,
            IsAvailable = isAvailable,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        db.Riders.Add(rider);
        await db.SaveChangesAsync();
        return rider;
    }

    public static async Task<Order> SeedOrderAsync(
        AppDbContext db,
        Guid hospitalId,
        Guid pickupSiteId,
        Guid dropoffSiteId,
        Priority priority = Priority.Routine,
        SampleType sampleType = SampleType.Blood,
        OrderStatus status = OrderStatus.Pending,
        Guid? assignedRiderId = null,
        string? idempotencyKey = null,
        decimal price = 3000m,
        DateTimeOffset? now = null)
    {
        var utcNow = now ?? DateTimeOffset.UtcNow;
        var order = new Order
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            PickupSiteId = pickupSiteId,
            DropoffSiteId = dropoffSiteId,
            Priority = priority,
            SampleType = sampleType,
            Status = status,
            Price = price,
            DeadlineAt = utcNow.AddHours(24),
            AssignedRiderId = assignedRiderId,
            IdempotencyKey = idempotencyKey ?? Guid.NewGuid().ToString("N"),
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };

        if (status is not OrderStatus.Pending and not OrderStatus.Offered)
        {
            order.AcceptedAt = utcNow.AddMinutes(-30);
        }

        if (status is OrderStatus.PickedUp or OrderStatus.InTransit or OrderStatus.Delivered or OrderStatus.DeliveryFailed or OrderStatus.CancelRequested)
        {
            order.PickedUpAt = utcNow.AddMinutes(-20);
        }

        if (status is OrderStatus.InTransit or OrderStatus.Delivered)
        {
            order.InTransitAt = utcNow.AddMinutes(-10);
        }

        if (status is OrderStatus.Delivered or OrderStatus.DeliveryFailed or OrderStatus.Cancelled)
        {
            order.CompletedAt = utcNow.AddMinutes(-5);
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    public static async Task<Offer> SeedOfferAsync(
        AppDbContext db,
        Guid orderId,
        Guid riderId,
        OfferStatus status = OfferStatus.Open,
        DateTimeOffset? now = null)
    {
        var utcNow = now ?? DateTimeOffset.UtcNow;
        var offer = new Offer
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            RiderId = riderId,
            Status = status,
            CreatedAt = utcNow,
            ExpiresAt = utcNow.AddMinutes(2),
            RespondedAt = status == OfferStatus.Open ? null : utcNow
        };

        db.Offers.Add(offer);
        await db.SaveChangesAsync();
        return offer;
    }

    public static async Task<CancellationRule> SeedCancellationRuleAsync(
        AppDbContext db,
        DateTimeOffset effectiveFrom,
        decimal beforePercent = 15,
        decimal minFee = 1000,
        decimal afterPercent = 50,
        string createdBy = "admin",
        DateTimeOffset? now = null)
    {
        var rule = new CancellationRule
        {
            EffectiveFrom = effectiveFrom,
            CancellationFeePercentBeforePickup = beforePercent,
            CancellationMinimumFeeNgn = minFee,
            CancellationFeePercentAfterPickup = afterPercent,
            CreatedAt = now ?? DateTimeOffset.UtcNow,
            CreatedBy = createdBy
        };

        db.CancellationRules.Add(rule);
        await db.SaveChangesAsync();
        return rule;
    }

    public static async Task<OutboxMessage> SeedOutboxAsync(
        AppDbContext db,
        string eventName,
        string payload,
        DateTimeOffset? occurredAt = null,
        DateTimeOffset? publishedAt = null,
        DateTimeOffset? notifiedAt = null)
    {
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventName = eventName,
            Payload = payload,
            OccurredAt = occurredAt ?? DateTimeOffset.UtcNow,
            PublishedAt = publishedAt,
            NotifiedAt = notifiedAt
        };

        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
        return message;
    }

    public static async Task<Notification> SeedNotificationAsync(
        AppDbContext db,
        Guid sourceOutboxMessageId,
        NotificationRecipientType recipientType,
        Guid recipientId,
        string title = "Title",
        string body = "Body",
        DateTimeOffset? createdAt = null,
        DateTimeOffset? readAt = null,
        string? emailAddress = null,
        NotificationEmailStatus emailStatus = NotificationEmailStatus.NotRequired,
        Guid? orderId = null,
        Guid? offerId = null)
    {
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = sourceOutboxMessageId,
            RecipientType = recipientType,
            RecipientId = recipientId,
            Title = title,
            Body = body,
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            ReadAt = readAt,
            EmailAddress = emailAddress,
            EmailStatus = emailStatus,
            OrderId = orderId,
            OfferId = offerId
        };

        db.Notifications.Add(notification);
        await db.SaveChangesAsync();
        return notification;
    }

    public static string ComputePayloadHash(string requestBody)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(requestBody));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

using Microsoft.EntityFrameworkCore;
using Pulse.Audit;
using Pulse.Auth;
using Pulse.Dispatch;
using Pulse.Notifications;
using Pulse.Orders;

namespace Pulse.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string IdempotencyIndexName = "ux_orders_hospital_idempotency";
    public const string AcceptedOfferIndexName = "ux_offers_order_accepted";
    public const string OpenOfferOrderIndexName = "ux_offers_order_open";
    public const string OpenOfferRiderIndexName = "ux_offers_rider_open";
    public const string ActiveOrderRiderIndexName = "ux_orders_active_rider";
    public const string HospitalSiteIndexName = "ux_sites_hospital_id";
    public const string NotificationSourceRecipientIndexName = "ux_notifications_source_recipient";
    public const string CancellationRuleEffectiveTimeIndexName = "ux_cancellation_rules_effective_from";
    public const string PricingRuleEffectiveTimeIndexName = "ux_pricing_rules_effective_from";
    public const string TemperatureReadingIndexName = "ux_temperature_readings_reading_id";

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();
    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderEvent> OrderEvents => Set<OrderEvent>();
    public DbSet<TemperatureReading> TemperatureReadings => Set<TemperatureReading>();
    public DbSet<CancellationRule> CancellationRules => Set<CancellationRule>();
    public DbSet<PricingRule> PricingRules => Set<PricingRule>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<Rider> Riders => Set<Rider>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

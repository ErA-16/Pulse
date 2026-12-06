using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pulse.Auth;
using Pulse.Dispatch;
using Pulse.Orders;

namespace Pulse.Data;

public sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    public void Configure(EntityTypeBuilder<Site> b)
    {
        b.ToTable("sites", t =>
        {
            t.HasCheckConstraint("sites_hospital_location_changed_at",
                "\"HospitalId\" IS NULL OR \"LocationChangedAt\" IS NOT NULL");
            t.HasCheckConstraint("sites_latitude_range",
                "\"Latitude\" >= -90 AND \"Latitude\" <= 90");
            t.HasCheckConstraint("sites_longitude_range",
                "\"Longitude\" >= -180 AND \"Longitude\" <= 180");
        });
        b.HasKey(s => s.Id);
        b.Property(s => s.Name).HasMaxLength(128).IsRequired();
        b.Property(s => s.Type).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(s => s.Address).HasMaxLength(256).IsRequired();
        b.Property(s => s.LocationChangedAt).HasColumnType("timestamptz");

        b.HasOne<Hospital>().WithMany()
            .HasForeignKey(s => s.HospitalId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(s => s.HospitalId)
            .IsUnique()
            .HasFilter("\"HospitalId\" IS NOT NULL")
            .HasDatabaseName(AppDbContext.HospitalSiteIndexName);
        b.HasIndex(s => new { s.Name, s.Id })
            .HasFilter("\"HospitalId\" IS NULL")
            .HasDatabaseName("ix_sites_public_name");

        b.HasData(
            new Site
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name = "Lagos University Teaching Hospital",
                Type = SiteType.Hospital,
                Address = "6B Ojuelegba Road, Idi-Araba, Surulere, Lagos",
                Latitude = 6.5144,
                Longitude = 3.3609
            },
            new Site
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "National Blood Transfusion Service, Yaba",
                Type = SiteType.BloodBank,
                Address = "Yaba, Lagos",
                Latitude = 6.5099,
                Longitude = 3.3711
            },
            new Site
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                Name = "Synlab Ikeja",
                Type = SiteType.Lab,
                Address = "Ikeja, Lagos",
                Latitude = 6.6018,
                Longitude = 3.3515
            });
    }
}

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("orders", t =>
        {
            t.HasCheckConstraint("orders_price_nonnegative", "\"Price\" >= 0");
            t.HasCheckConstraint("orders_sites_differ", "\"PickupSiteId\" <> \"DropoffSiteId\"");
            t.HasCheckConstraint("orders_timing_pending_offered_none",
                "\"Status\" NOT IN ('Pending', 'Offered') OR (\"AcceptedAt\" IS NULL AND \"PickedUpAt\" IS NULL AND \"InTransitAt\" IS NULL AND \"CompletedAt\" IS NULL)");
            t.HasCheckConstraint("orders_timing_accepted_at_required",
                "\"Status\" NOT IN ('Accepted', 'PickedUp', 'InTransit', 'Delivered', 'DeliveryFailed', 'CancelRequested') OR \"AcceptedAt\" IS NOT NULL");
            t.HasCheckConstraint("orders_timing_picked_up_at_required",
                "\"Status\" NOT IN ('PickedUp', 'InTransit', 'Delivered', 'DeliveryFailed', 'CancelRequested') OR \"PickedUpAt\" IS NOT NULL");
            t.HasCheckConstraint("orders_timing_in_transit_at_required",
                "\"Status\" NOT IN ('InTransit', 'Delivered') OR \"InTransitAt\" IS NOT NULL");
            t.HasCheckConstraint("orders_timing_completed_at",
                "(\"Status\" IN ('Delivered', 'DeliveryFailed', 'Cancelled') AND \"CompletedAt\" IS NOT NULL) OR (\"Status\" NOT IN ('Delivered', 'DeliveryFailed', 'Cancelled') AND \"CompletedAt\" IS NULL)");
            t.HasCheckConstraint("orders_timing_accepted_no_later",
                "\"Status\" <> 'Accepted' OR (\"PickedUpAt\" IS NULL AND \"InTransitAt\" IS NULL AND \"CompletedAt\" IS NULL)");
            t.HasCheckConstraint("orders_timing_picked_up_no_later",
                "\"Status\" <> 'PickedUp' OR (\"InTransitAt\" IS NULL AND \"CompletedAt\" IS NULL)");
            t.HasCheckConstraint("orders_timing_sequence",
                "(\"PickedUpAt\" IS NULL OR \"AcceptedAt\" IS NOT NULL) AND (\"InTransitAt\" IS NULL OR \"PickedUpAt\" IS NOT NULL)");
            t.HasCheckConstraint("orders_sample_decision_values",
                "\"SampleDecision\" IN ('Pending', 'Accepted', 'Rejected')");
            t.HasCheckConstraint("orders_sample_decision_timing",
                "\"SampleDecision\" = 'Pending' OR \"SampleDecisionAt\" IS NOT NULL");
            t.HasCheckConstraint("orders_sample_decision_flagged",
                "\"SampleDecision\" = 'Pending' OR \"IsFlagged\" = TRUE");
            t.HasCheckConstraint("orders_sample_rejection_reason",
                "\"SampleDecision\" <> 'Rejected' OR (\"SampleDecisionReason\" IS NOT NULL AND LENGTH(TRIM(\"SampleDecisionReason\")) > 0)");
        });
        b.HasKey(o => o.Id);

        b.Property(o => o.IdempotencyKey).HasMaxLength(128).IsRequired();
        b.Property(o => o.Priority).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(o => o.SampleType).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(o => o.Price).HasPrecision(12, 2).IsRequired();
        b.Property(o => o.DeadlineAt).HasColumnType("timestamptz").IsRequired();
        b.Property(o => o.AcceptedAt).HasColumnType("timestamptz");
        b.Property(o => o.PickedUpAt).HasColumnType("timestamptz");
        b.Property(o => o.InTransitAt).HasColumnType("timestamptz");
        b.Property(o => o.CompletedAt).HasColumnType("timestamptz");
        b.Property(o => o.LastDispatchAttemptAt).HasColumnType("timestamptz");
        b.Property(o => o.LatestTemperatureC).HasPrecision(5, 2);
        b.Property(o => o.IsFlagged).HasDefaultValue(false).IsRequired();
        b.Property(o => o.FlaggedAt).HasColumnType("timestamptz");
        b.Property(o => o.SampleDecision).HasConversion<string>().HasMaxLength(16).HasDefaultValue(SampleDecision.Pending).IsRequired();
        b.Property(o => o.SampleDecisionAt).HasColumnType("timestamptz");
        b.Property(o => o.SampleDecisionReason).HasMaxLength(256);
        b.Property(o => o.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(o => o.UpdatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(o => o.Version).IsRowVersion();

        b.HasIndex(o => new { o.HospitalId, o.IdempotencyKey })
            .IsUnique()
            .HasDatabaseName(AppDbContext.IdempotencyIndexName);
        b.HasIndex(o => new { o.Status, o.DeadlineAt }).HasDatabaseName("ix_orders_status_deadline");
        b.HasIndex(o => new { o.Status, o.LastDispatchAttemptAt })
            .HasDatabaseName("ix_orders_status_last_dispatch");
        b.HasIndex(o => new { o.HospitalId, o.CreatedAt, o.Id })
            .HasDatabaseName("ix_orders_hospital_created");
        b.HasIndex(o => new { o.HospitalId, o.Status, o.CreatedAt, o.Id })
            .HasDatabaseName("ix_orders_hospital_status_created");
        b.HasIndex(o => new { o.CreatedAt, o.Id })
            .HasDatabaseName("ix_orders_created");
        b.HasIndex(o => new { o.Status, o.CreatedAt, o.Id })
            .HasDatabaseName("ix_orders_status_created");
        b.HasIndex(o => new { o.HospitalId, o.IsFlagged, o.CreatedAt, o.Id })
            .HasDatabaseName("ix_orders_hospital_flagged_created");

        b.HasOne(o => o.PickupSite).WithMany()
            .HasForeignKey(o => o.PickupSiteId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(o => o.DropoffSite).WithMany()
            .HasForeignKey(o => o.DropoffSiteId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Hospital>().WithMany()
            .HasForeignKey(o => o.HospitalId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TemperatureReadingConfiguration : IEntityTypeConfiguration<TemperatureReading>
{
    public void Configure(EntityTypeBuilder<TemperatureReading> b)
    {
        b.ToTable("temperature_readings", t =>
        {
            t.HasCheckConstraint("temperature_readings_temperature_range", "\"TemperatureC\" >= -50 AND \"TemperatureC\" <= 50");
        });
        b.HasKey(r => r.Id);

        b.Property(r => r.TemperatureC).HasPrecision(5, 2).IsRequired();
        b.Property(r => r.RecordedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(r => r.ReadingId).HasMaxLength(128).IsRequired();

        b.HasOne(r => r.Order).WithMany()
            .HasForeignKey(r => r.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Rider>().WithMany()
            .HasForeignKey(r => r.RiderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => r.RiderId).HasDatabaseName("ix_temperature_readings_rider");
        b.HasIndex(r => r.ReadingId).IsUnique().HasDatabaseName("ux_temperature_readings_reading_id");
        b.HasIndex(r => new { r.OrderId, r.RecordedAt, r.Id }).HasDatabaseName("ix_temperature_readings_order_recorded");
    }
}

public sealed class OrderEventConfiguration : IEntityTypeConfiguration<OrderEvent>
{
    public void Configure(EntityTypeBuilder<OrderEvent> b)
    {
        b.ToTable("order_events", t =>
        {
            t.HasCheckConstraint("order_events_rule_version_positive", "\"RuleVersion\" IS NULL OR \"RuleVersion\" >= 1");
        });
        b.HasKey(e => e.Id);

        b.Property(e => e.Actor).HasMaxLength(255).IsRequired();
        b.Property(e => e.FromStatus).HasConversion<string>().HasMaxLength(24);
        b.Property(e => e.ToStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
        b.Property(e => e.Fee).HasPrecision(12, 2);
        b.Property(e => e.RuleVersion);
        b.Property(e => e.Reason).HasMaxLength(256);
        b.Property(e => e.CreatedAt).HasColumnType("timestamptz").IsRequired();

        b.HasOne(e => e.Order).WithMany()
            .HasForeignKey(e => e.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CancellationRule>().WithMany()
            .HasForeignKey(e => e.RuleVersion)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(e => new { e.OrderId, e.CreatedAt, e.Id }).HasDatabaseName("ix_order_events_order_created");
    }
}

public sealed class CancellationRuleConfiguration : IEntityTypeConfiguration<CancellationRule>
{
    public void Configure(EntityTypeBuilder<CancellationRule> b)
    {
        b.ToTable("cancellation_rules", t =>
        {
            t.HasCheckConstraint("cancellation_rules_before_pickup_percent_range",
                "\"CancellationFeePercentBeforePickup\" >= 0 AND \"CancellationFeePercentBeforePickup\" <= 100");
            t.HasCheckConstraint("cancellation_rules_after_pickup_percent_range",
                "\"CancellationFeePercentAfterPickup\" >= 0 AND \"CancellationFeePercentAfterPickup\" <= 100");
            t.HasCheckConstraint("cancellation_rules_minimum_nonnegative",
                "\"CancellationMinimumFeeNgn\" >= 0");
            t.HasCheckConstraint("cancellation_rules_version_positive",
                "\"Version\" >= 1");
        });
        b.HasKey(r => r.Version);

        b.Property(r => r.Version)
            .HasDefaultValueSql("public.next_cancellation_rule_version()")
            .ValueGeneratedOnAdd();
        b.Property(r => r.EffectiveFrom).HasColumnType("timestamptz").IsRequired();
        b.Property(r => r.CancellationFeePercentBeforePickup).HasPrecision(5, 2).IsRequired();
        b.Property(r => r.CancellationMinimumFeeNgn).HasPrecision(12, 2).IsRequired();
        b.Property(r => r.CancellationFeePercentAfterPickup).HasPrecision(5, 2).IsRequired();
        b.Property(r => r.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(r => r.CreatedBy).HasMaxLength(255).IsRequired();
        b.Property(r => r.Notes).HasMaxLength(256);

        b.HasIndex(r => r.EffectiveFrom)
            .IsUnique()
            .HasDatabaseName(AppDbContext.CancellationRuleEffectiveTimeIndexName);

        b.HasData(new CancellationRule
        {
            Version = 1,
            EffectiveFrom = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            CancellationFeePercentBeforePickup = 15,
            CancellationMinimumFeeNgn = 1000,
            CancellationFeePercentAfterPickup = 50,
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            CreatedBy = "system"
        });
    }
}

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("outbox_messages");
        b.HasKey(m => m.Id);

        b.Property(m => m.EventName).HasMaxLength(64).IsRequired();
        b.Property(m => m.Payload).IsRequired();
        b.Property(m => m.OccurredAt).HasColumnType("timestamptz").IsRequired();
        b.Property(m => m.PublishedAt).HasColumnType("timestamptz");
        b.Property(m => m.NotifiedAt).HasColumnType("timestamptz");

        b.HasIndex(m => m.OccurredAt)
            .HasDatabaseName("ix_outbox_messages_unpublished")
            .HasFilter("\"PublishedAt\" IS NULL");
        b.HasIndex(m => new { m.NotifiedAt, m.OccurredAt, m.Id })
            .HasDatabaseName("ix_outbox_messages_unnotified")
            .HasFilter("\"NotifiedAt\" IS NULL");
    }
}

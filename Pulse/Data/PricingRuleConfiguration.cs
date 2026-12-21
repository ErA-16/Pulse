using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pulse.Orders;

namespace Pulse.Data;

public sealed class PricingRuleConfiguration : IEntityTypeConfiguration<PricingRule>
{
    public void Configure(EntityTypeBuilder<PricingRule> b)
    {
        b.ToTable("pricing_rules", t =>
        {
            t.HasCheckConstraint("pricing_rules_version_positive", "\"Version\" >= 1");
            t.HasCheckConstraint("pricing_rules_base_fee_nonnegative", "\"BaseFeeNgn\" >= 0");
            t.HasCheckConstraint("pricing_rules_fee_per_km_nonnegative", "\"FeePerKmNgn\" >= 0");
            t.HasCheckConstraint("pricing_rules_routine_multiplier_positive", "\"RoutineMultiplier\" > 0");
            t.HasCheckConstraint("pricing_rules_urgent_multiplier_positive", "\"UrgentMultiplier\" > 0");
            t.HasCheckConstraint("pricing_rules_stat_multiplier_positive", "\"StatMultiplier\" > 0");
            t.HasCheckConstraint("pricing_rules_routine_deadline_range", "\"RoutineDeadlineMinutes\" >= 1 AND \"RoutineDeadlineMinutes\" <= 2880");
            t.HasCheckConstraint("pricing_rules_urgent_deadline_range", "\"UrgentDeadlineMinutes\" >= 1 AND \"UrgentDeadlineMinutes\" <= 2880");
            t.HasCheckConstraint("pricing_rules_stat_deadline_range", "\"StatDeadlineMinutes\" >= 1 AND \"StatDeadlineMinutes\" <= 2880");
            t.HasCheckConstraint("pricing_rules_temperature_range", "\"TemperatureMinC\" >= -50 AND \"TemperatureMaxC\" <= 50 AND \"TemperatureMinC\" < \"TemperatureMaxC\"");
        });
        b.HasKey(r => r.Version);

        b.Property(r => r.Version)
            .HasDefaultValueSql("public.next_pricing_rule_version()")
            .ValueGeneratedOnAdd();
        b.Property(r => r.EffectiveFrom).HasColumnType("timestamptz").IsRequired();
        b.Property(r => r.BaseFeeNgn).HasPrecision(12, 2).IsRequired();
        b.Property(r => r.FeePerKmNgn).HasPrecision(12, 2).IsRequired();
        b.Property(r => r.RoutineMultiplier).HasPrecision(5, 2).IsRequired();
        b.Property(r => r.UrgentMultiplier).HasPrecision(5, 2).IsRequired();
        b.Property(r => r.StatMultiplier).HasPrecision(5, 2).IsRequired();
        b.Property(r => r.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(r => r.CreatedBy).HasMaxLength(255).IsRequired();
        b.Property(r => r.Notes).HasMaxLength(256);

        b.HasIndex(r => r.EffectiveFrom)
            .IsUnique()
            .HasDatabaseName(AppDbContext.PricingRuleEffectiveTimeIndexName);

        b.HasData(new PricingRule
        {
            Version = 1,
            EffectiveFrom = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            BaseFeeNgn = 2000,
            FeePerKmNgn = 250,
            RoutineMultiplier = 1.0m,
            UrgentMultiplier = 1.5m,
            StatMultiplier = 2.0m,
            RoutineDeadlineMinutes = 1440,
            UrgentDeadlineMinutes = 240,
            StatDeadlineMinutes = 90,
            TemperatureMinC = 2.0m,
            TemperatureMaxC = 8.0m,
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            CreatedBy = "system"
        });
    }
}

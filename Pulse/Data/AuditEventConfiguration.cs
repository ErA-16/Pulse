using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pulse.Audit;

namespace Pulse.Data;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> b)
    {
        b.ToTable("audit_events");
        b.HasKey(e => e.Id);

        b.Property(e => e.Id).ValueGeneratedOnAdd();
        b.Property(e => e.OccurredAt).HasColumnType("timestamptz").IsRequired();
        b.Property(e => e.ActorType).HasMaxLength(16).IsRequired();
        b.Property(e => e.ActorId);
        b.Property(e => e.ActorName).HasMaxLength(255).IsRequired();
        b.Property(e => e.Action).HasMaxLength(64).IsRequired();
        b.Property(e => e.EntityType).HasMaxLength(32).IsRequired();
        b.Property(e => e.EntityId).HasMaxLength(64).IsRequired();
        b.Property(e => e.CorrelationId).HasMaxLength(64);
        b.Property(e => e.Details).HasColumnType("jsonb").HasDefaultValue("{}").IsRequired();

        b.HasIndex(e => e.OccurredAt).HasDatabaseName("ix_audit_events_occurred_at");
        b.HasIndex(e => new { e.ActorType, e.ActorId, e.Id }).HasDatabaseName("ix_audit_events_actor");
        b.HasIndex(e => new { e.EntityType, e.EntityId, e.Id }).HasDatabaseName("ix_audit_events_entity");
        b.HasIndex(e => new { e.Action, e.Id }).HasDatabaseName("ix_audit_events_action");
    }
}

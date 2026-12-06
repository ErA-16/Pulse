using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pulse.Dispatch;
using Pulse.Notifications;
using Pulse.Orders;

namespace Pulse.Data;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications", t =>
        {
            t.HasCheckConstraint("notifications_recipient_type_valid", "\"RecipientType\" IN ('Hospital', 'Rider')");
            t.HasCheckConstraint("notifications_email_status_valid", "\"EmailStatus\" IN ('NotRequired', 'Pending', 'Sent', 'Failed')");
            t.HasCheckConstraint("notifications_email_attempts_nonnegative", "\"EmailAttempts\" >= 0");
            t.HasCheckConstraint("notifications_email_address_required", "\"EmailStatus\" = 'NotRequired' OR \"EmailAddress\" IS NOT NULL");
        });
        b.HasKey(n => n.Id);

        b.Property(n => n.SourceOutboxMessageId).IsRequired();
        b.Property(n => n.RecipientType).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(n => n.RecipientId).IsRequired();
        b.Property(n => n.Title).HasMaxLength(128).IsRequired();
        b.Property(n => n.Body).HasMaxLength(512).IsRequired();
        b.Property(n => n.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(n => n.ReadAt).HasColumnType("timestamptz");
        b.Property(n => n.EmailAddress).HasMaxLength(320);
        b.Property(n => n.EmailStatus).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(n => n.EmailAttempts).HasDefaultValue(0).IsRequired();
        b.Property(n => n.EmailNextAttemptAt).HasColumnType("timestamptz");
        b.Property(n => n.EmailSentAt).HasColumnType("timestamptz");
        b.Property(n => n.EmailLastError).HasMaxLength(512);

        b.HasOne<OutboxMessage>().WithMany()
            .HasForeignKey(n => n.SourceOutboxMessageId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Order>().WithMany()
            .HasForeignKey(n => n.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Offer>().WithMany()
            .HasForeignKey(n => n.OfferId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(n => new { n.SourceOutboxMessageId, n.RecipientType, n.RecipientId })
            .IsUnique()
            .HasDatabaseName(AppDbContext.NotificationSourceRecipientIndexName);
        b.HasIndex(n => new { n.RecipientType, n.RecipientId, n.CreatedAt, n.Id })
            .HasDatabaseName("ix_notifications_recipient_created");
        b.HasIndex(n => new { n.RecipientType, n.RecipientId, n.ReadAt, n.CreatedAt, n.Id })
            .HasFilter("\"ReadAt\" IS NULL")
            .HasDatabaseName("ix_notifications_recipient_unread");
        b.HasIndex(n => new { n.EmailStatus, n.EmailNextAttemptAt })
            .HasFilter("\"EmailStatus\" = 'Pending'")
            .HasDatabaseName("ix_notifications_email_due");
        b.HasIndex(n => n.OrderId)
            .HasDatabaseName("ix_notifications_order_id");
        b.HasIndex(n => n.OfferId)
            .HasDatabaseName("ix_notifications_offer_id");
    }
}

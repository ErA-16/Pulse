using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pulse.Admin;
using Pulse.Dispatch;
using Pulse.Orders;


namespace Pulse.Data;

public sealed class RiderConfiguration : IEntityTypeConfiguration<Rider>
{
    public void Configure(EntityTypeBuilder<Rider> b)
    {
        b.ToTable("riders", t =>
        {
            t.HasCheckConstraint(
                "riders_location_complete",
                "(\"LastLatitude\" IS NULL AND \"LastLongitude\" IS NULL AND \"LocationUpdatedAt\" IS NULL) OR (\"LastLatitude\" IS NOT NULL AND \"LastLongitude\" IS NOT NULL AND \"LocationUpdatedAt\" IS NOT NULL)");
            t.HasCheckConstraint(
                "riders_latitude_range",
                "\"LastLatitude\" IS NULL OR (\"LastLatitude\" >= -90 AND \"LastLatitude\" <= 90)");
            t.HasCheckConstraint(
                "riders_longitude_range",
                "\"LastLongitude\" IS NULL OR (\"LastLongitude\" >= -180 AND \"LastLongitude\" <= 180)");
            t.HasCheckConstraint(
                "riders_approval_review",
                "(\"ApprovalStatus\" = 'Pending' AND \"ReviewedAt\" IS NULL AND \"ReviewedBy\" IS NULL AND \"RejectionReason\" IS NULL) OR (\"ApprovalStatus\" = 'Approved' AND \"ReviewedAt\" IS NOT NULL AND \"ReviewedBy\" IS NOT NULL AND \"RejectionReason\" IS NULL) OR (\"ApprovalStatus\" = 'Rejected' AND \"ReviewedAt\" IS NOT NULL AND \"ReviewedBy\" IS NOT NULL AND \"RejectionReason\" IS NOT NULL)");
            t.HasCheckConstraint(
                "riders_available_requires_approval",
                "\"ApprovalStatus\" = 'Approved' OR \"IsAvailable\" = false");
        });
        b.HasKey(r => r.Id);

        b.Property(r => r.Auth0UserId).HasMaxLength(255).IsRequired();
        b.Property(r => r.Email).HasMaxLength(256);
        b.Property(r => r.DisplayName).HasMaxLength(128);
        b.Property(r => r.PhoneNumber).HasMaxLength(32).IsRequired();
        b.Property(r => r.ApprovalStatus).HasConversion<string>().HasMaxLength(16).IsRequired().HasDefaultValue(RiderApprovalStatus.Pending);
        b.Property(r => r.ReviewedAt).HasColumnType("timestamptz");
        b.Property(r => r.ReviewedBy).HasMaxLength(255);
        b.Property(r => r.RejectionReason).HasMaxLength(256);
        b.Property(r => r.IsAvailable).HasDefaultValue(true).IsRequired();
        b.Property(r => r.LastLatitude).HasColumnType("double precision");
        b.Property(r => r.LastLongitude).HasColumnType("double precision");
        b.Property(r => r.LocationUpdatedAt).HasColumnType("timestamptz");
        b.Property(r => r.LastOfferedAt).HasColumnType("timestamptz");
        b.Property(r => r.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(r => r.UpdatedAt).HasColumnType("timestamptz").IsRequired();

        b.HasIndex(r => r.Auth0UserId)
            .IsUnique()
            .HasDatabaseName("ux_riders_auth0_user_id");
        b.HasIndex(r => r.PhoneNumber)
            .IsUnique()
            .HasDatabaseName("ux_riders_phone_number");
        b.HasIndex(r => r.Email)
            .IsUnique()
            .HasFilter("\"Email\" IS NOT NULL")
            .HasDatabaseName("ux_riders_email");
        b.HasIndex(r => new { r.ApprovalStatus, r.CreatedAt, r.Id })
            .HasDatabaseName("ix_riders_approval_created");
        b.HasIndex(r => new { r.CreatedAt, r.Id })
            .HasDatabaseName("ix_riders_created");
        b.HasIndex(r => new { r.IsAvailable, r.LastOfferedAt })
            .HasDatabaseName("ix_riders_available_last_offered");
    }
}

public sealed class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> b)
    {
        b.ToTable("offers", t =>
        {
            t.HasCheckConstraint("offers_expires_after_created", "\"ExpiresAt\" > \"CreatedAt\"");
            t.HasCheckConstraint("offers_status_valid", "\"Status\" IN ('Open', 'Accepted', 'Declined', 'Expired', 'Cancelled')");
        });
        b.HasKey(o => o.Id);

        b.Property(o => o.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(o => o.ExpiresAt).HasColumnType("timestamptz").IsRequired();
        b.Property(o => o.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(o => o.RespondedAt).HasColumnType("timestamptz");
        b.Property(o => o.Version).IsRowVersion();

        b.HasOne(o => o.Order).WithMany()
            .HasForeignKey(o => o.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Rider>().WithMany()
            .HasForeignKey(o => o.RiderId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(o => o.OrderId, AppDbContext.AcceptedOfferIndexName)
            .IsUnique()
            .HasFilter("\"Status\" = 'Accepted'");
        b.HasIndex(o => o.OrderId, AppDbContext.OpenOfferOrderIndexName)
            .IsUnique()
            .HasFilter("\"Status\" = 'Open'");
        b.HasIndex(o => o.RiderId, AppDbContext.OpenOfferRiderIndexName)
            .IsUnique()
            .HasFilter("\"Status\" = 'Open'");
        b.HasIndex(o => new { o.RiderId, o.Status, o.ExpiresAt })
            .HasDatabaseName("ix_offers_rider_status_expires");
        b.HasIndex(o => new { o.Status, o.ExpiresAt })
            .HasDatabaseName("ix_offers_status_expires");
        b.HasIndex(o => new { o.OrderId, o.Status })
            .HasDatabaseName("ix_offers_order_status");
    }
}

public sealed class OrderRiderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.HasOne(o => o.AssignedRider).WithMany()
            .HasForeignKey(o => o.AssignedRiderId)
            .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(o => o.AssignedRiderId, "ix_orders_assigned_rider");
        b.HasIndex(o => new { o.AssignedRiderId, o.CompletedAt, o.Id }, "ix_orders_rider_completed")
            .HasFilter("\"CompletedAt\" IS NOT NULL");
        b.HasIndex(o => o.AssignedRiderId, AppDbContext.ActiveOrderRiderIndexName)
            .IsUnique()
            .HasFilter("\"AssignedRiderId\" IS NOT NULL AND \"Status\" IN ('Accepted', 'PickedUp', 'InTransit', 'CancelRequested', 'SlaBreached')");
    }
}

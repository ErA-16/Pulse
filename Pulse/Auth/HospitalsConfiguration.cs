using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Pulse.Auth;

public sealed class HospitalConfiguration : IEntityTypeConfiguration<Hospital>
{
    public void Configure(EntityTypeBuilder<Hospital> b)
    {
        b.ToTable("hospitals");
        b.HasKey(h => h.Id);

        b.Property(h => h.Name).HasMaxLength(200).IsRequired();
        b.Property(h => h.OwnerEmail).HasMaxLength(256);
        b.Property(h => h.CreatedAt).HasColumnType("timestamptz").IsRequired();

        b.HasIndex(h => h.OwnerEmail)
            .IsUnique()
            .HasFilter("\"OwnerEmail\" IS NOT NULL")
            .HasDatabaseName("ux_hospitals_owner_email");

        b.HasData(
            new Hospital
            {
                Id = Guid.Parse("9f1c2a3b-4d5e-4f60-8a7b-1c2d3e4f5a6b"),
                Name = "hospital1",
                OwnerEmail = "hospital1@gmail.com",
                CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
            });
    }
}

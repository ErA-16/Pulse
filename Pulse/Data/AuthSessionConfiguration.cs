using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pulse.Auth;

namespace Pulse.Data;

public sealed class AuthSessionConfiguration : IEntityTypeConfiguration<AuthSession>
{
    public void Configure(EntityTypeBuilder<AuthSession> b)
    {
        b.ToTable("auth_sessions");
        b.HasKey(s => s.Id);

        b.Property(s => s.Id).HasMaxLength(64).IsRequired();
        b.Property(s => s.Subject).HasMaxLength(256).IsRequired();
        b.Property(s => s.Ticket).HasColumnType("bytea").IsRequired();
        b.Property(s => s.CreatedAt).HasColumnType("timestamptz").IsRequired();
        b.Property(s => s.LastSeenAt).HasColumnType("timestamptz").IsRequired();
        b.Property(s => s.ExpiresAt).HasColumnType("timestamptz").IsRequired();

        b.HasIndex(s => s.ExpiresAt)
            .HasDatabaseName("ix_auth_sessions_expires_at");
        b.HasIndex(s => s.LastSeenAt)
            .HasDatabaseName("ix_auth_sessions_last_seen_at");
        b.HasIndex(s => s.Subject)
            .HasDatabaseName("ix_auth_sessions_subject");
    }
}

using LoadBalancer.Sidecar.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoadBalancer.Sidecar.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(user => user.Id);

        builder.Property(user => user.Id)
            .HasColumnName("id");

        builder.Property(user => user.TenantId)
            .HasColumnName("tenant_id")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(user => user.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(user => user.Email)
            .HasColumnName("email")
            .HasMaxLength(320);

        builder.Property(user => user.PhoneNumber)
            .HasColumnName("phone_number")
            .HasMaxLength(32);

        builder.Property(user => user.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .IsRequired();

        builder.HasIndex(user => user.TenantId)
            .HasDatabaseName("ix_users_tenant_id");

        builder.HasIndex(user => user.Email)
            .HasDatabaseName("ix_users_email")
            .IsUnique()
            .HasFilter("email is not null");

        builder.HasIndex(user => user.PhoneNumber)
            .HasDatabaseName("ix_users_phone_number")
            .IsUnique()
            .HasFilter("phone_number is not null");
    }
}

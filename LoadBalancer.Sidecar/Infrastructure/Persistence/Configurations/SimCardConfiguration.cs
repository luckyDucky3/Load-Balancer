using LoadBalancer.Sidecar.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LoadBalancer.Sidecar.Infrastructure.Persistence.Configurations;

public sealed class SimCardConfiguration : IEntityTypeConfiguration<SimCard>
{
    public void Configure(EntityTypeBuilder<SimCard> builder)
    {
        builder.ToTable("sim_cards");

        builder.HasKey(simCard => simCard.Id);

        builder.Property(simCard => simCard.Id)
            .HasColumnName("id");

        builder.Property(simCard => simCard.TenantId)
            .HasColumnName("tenant_id")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(simCard => simCard.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(simCard => simCard.Iccid)
            .HasColumnName("iccid")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(simCard => simCard.Msisdn)
            .HasColumnName("msisdn")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(simCard => simCard.Status)
            .HasColumnName("status")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(simCard => simCard.ActivatedAtUtc)
            .HasColumnName("activated_at_utc");

        builder.HasOne(simCard => simCard.User)
            .WithMany(user => user.SimCards)
            .HasForeignKey(simCard => simCard.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(simCard => simCard.TenantId)
            .HasDatabaseName("ix_sim_cards_tenant_id");

        builder.HasIndex(simCard => simCard.UserId)
            .HasDatabaseName("ix_sim_cards_user_id");

        builder.HasIndex(simCard => simCard.Iccid)
            .HasDatabaseName("ix_sim_cards_iccid")
            .IsUnique();

        builder.HasIndex(simCard => simCard.Msisdn)
            .HasDatabaseName("ix_sim_cards_msisdn")
            .IsUnique();
    }
}

using LoadBalancer.Sidecar.Domain.Entities;
using LoadBalancer.Sidecar.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LoadBalancer.Sidecar.Infrastructure.Persistence;

public sealed class SidecarDbContext : DbContext
{
    public SidecarDbContext(DbContextOptions<SidecarDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<SimCard> SimCards => Set<SimCard>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new SimCardConfiguration());
    }
}

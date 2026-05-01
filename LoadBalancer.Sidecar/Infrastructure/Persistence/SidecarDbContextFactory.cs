using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LoadBalancer.Sidecar.Infrastructure.Persistence;

public sealed class SidecarDbContextFactory : IDesignTimeDbContextFactory<SidecarDbContext>
{
    public SidecarDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("Sidecar__ConnectionString") ??
            "Host=localhost;Port=5433;Database=shard1db;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<SidecarDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new SidecarDbContext(options);
    }
}

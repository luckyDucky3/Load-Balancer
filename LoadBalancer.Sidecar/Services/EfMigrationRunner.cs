using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

/// <summary>
/// Применяет EF Core migrations к PostgreSQL-инстансу текущего sidecar.
/// </summary>
public sealed class EfMigrationRunner : IMigrationRunner
{
    private readonly SidecarDbContext _dbContext;
    private readonly SidecarOptions _options;
    private readonly ILogger<EfMigrationRunner> _logger;

    public EfMigrationRunner(
        SidecarDbContext dbContext,
        IOptions<SidecarOptions> options,
        ILogger<EfMigrationRunner> logger)
    {
        _dbContext = dbContext;
        _options = options.Value;
        _logger = logger;
    }

    public async Task ApplyPendingMigrationsAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Applying EF migrations for shard {ShardId}.", _options.ShardId);
        await _dbContext.Database.MigrateAsync(cancellationToken);
        _logger.LogInformation("EF migrations applied for shard {ShardId}.", _options.ShardId);
    }
}

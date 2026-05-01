namespace LoadBalancer.Sidecar.Services;

public interface IMigrationRunner
{
    Task ApplyPendingMigrationsAsync(CancellationToken cancellationToken);
}

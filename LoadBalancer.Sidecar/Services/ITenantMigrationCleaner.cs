using LoadBalancer.Sidecar.Models;

namespace LoadBalancer.Sidecar.Services;

public interface ITenantMigrationCleaner
{
    Task<TenantMigrationCleanupResult> DeleteTenantAsync(
        string tenantId,
        CancellationToken cancellationToken);
}

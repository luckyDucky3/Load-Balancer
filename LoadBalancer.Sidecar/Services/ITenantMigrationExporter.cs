using LoadBalancer.Contracts.Requests;

namespace LoadBalancer.Sidecar.Services;

public interface ITenantMigrationExporter
{
    Task<TenantMigrationPackageRequest> ExportAsync(
        Guid planId,
        string tenantId,
        CancellationToken cancellationToken);
}

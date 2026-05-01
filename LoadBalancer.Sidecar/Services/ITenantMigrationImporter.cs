using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;

namespace LoadBalancer.Sidecar.Services;

public interface ITenantMigrationImporter
{
    Task<TenantMigrationImportResponse> ImportAsync(
        TenantMigrationPackageRequest package,
        CancellationToken cancellationToken);
}

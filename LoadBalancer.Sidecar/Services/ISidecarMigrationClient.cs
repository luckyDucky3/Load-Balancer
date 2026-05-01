using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;

namespace LoadBalancer.Sidecar.Services;

public interface ISidecarMigrationClient
{
    Task<ShardMetricsInput> GetCurrentMetricsAsync(
        string shardId,
        CancellationToken cancellationToken);

    Task<TenantMigrationImportResponse> ImportAsync(
        string targetShardId,
        TenantMigrationPackageRequest package,
        CancellationToken cancellationToken);
}

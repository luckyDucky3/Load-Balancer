using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;

namespace LoadBalancer.Sidecar.Services;

public interface ILoadBalancerClient
{
    Task<BatchShardMetricsResponse?> SendShardMetricsAsync(ShardMetricsInput metrics, CancellationToken cancellationToken);

    Task<IReadOnlyList<MigrationPlanResponse>> GetMigrationPlansAsync(CancellationToken cancellationToken);

    Task<MigrationPlanResponse?> TryAcquireMigrationPlanLeaseAsync(
        Guid planId,
        string leaseOwner,
        CancellationToken cancellationToken);

    Task<MigrationCompletionResponse?> CompleteMigrationAsync(Guid planId, CompleteMigrationRequest request, CancellationToken cancellationToken);
}

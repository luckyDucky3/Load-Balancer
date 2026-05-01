using LoadBalancer.Contracts.Requests;

namespace LoadBalancer.Sidecar.Services;

public interface ITenantMetricsCollector
{
    Task<IReadOnlyList<TenantContributionInput>> CollectAsync(CancellationToken cancellationToken);
}

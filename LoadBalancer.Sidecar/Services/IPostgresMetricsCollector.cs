using LoadBalancer.Contracts.Requests;

namespace LoadBalancer.Sidecar.Services;

public interface IPostgresMetricsCollector
{
    Task<ShardMetricsInput> CollectAsync(CancellationToken cancellationToken);
}

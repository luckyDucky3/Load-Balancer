using LoadBalancer.Sidecar.Models;

namespace LoadBalancer.Sidecar.Services;

public interface IResourceMetricsCollector
{
    Task<ResourceMetrics> CollectAsync(CancellationToken cancellationToken);
}

namespace LoadBalancer.Sidecar.Models;

public sealed record PostgresShardRuntimeMetrics(
    decimal RequestLoadRatio,
    decimal IoUsage,
    decimal EstimatedDataSizeGb);

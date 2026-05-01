namespace LoadBalancer.Sidecar.Models;

public sealed record ResourceMetrics(
    decimal CpuUsage,
    decimal RamUsage);

using System.ComponentModel.DataAnnotations;

namespace LoadBalancer.Sidecar.Configuration;

/// <summary>
/// Настройки sidecar-агента, которые приходят из конфигурации и переменных окружения.
/// </summary>
public sealed class SidecarOptions
{
    public const string SectionName = "Sidecar";

    [Required]
    public string ShardId { get; init; } = string.Empty;

    [Required]
    public string ConnectionString { get; init; } = string.Empty;

    [Required]
    [Url]
    public string LoadBalancerBaseUrl { get; init; } = string.Empty;

    [Required]
    public string DatabaseContainerName { get; init; } = string.Empty;

    [Required]
    public string DockerSocketPath { get; init; } = "/var/run/docker.sock";

    [Range(1, 3600)]
    public int MetricsIntervalSeconds { get; init; } = 15;

    [Range(1, 3600)]
    public int PlansPollIntervalSeconds { get; init; } = 20;

    public Dictionary<string, string> ShardSidecarBaseUrls { get; init; } = [];

    [Range(0.0, 1.0)]
    public decimal DefaultCpuUsage { get; init; } = 0.35m;

    [Range(0.0, 1.0)]
    public decimal DefaultRamUsage { get; init; } = 0.40m;

    [Range(0.0, 1.0)]
    public decimal DefaultIoUsage { get; init; } = 0.15m;

}

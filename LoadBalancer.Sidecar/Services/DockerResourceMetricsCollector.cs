using System.Net.Sockets;
using System.Text.Json;
using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Models;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

/// <summary>
/// Снимает CPU/RAM контейнера базы данных через Docker Engine API.
/// </summary>
public sealed class DockerResourceMetricsCollector : IResourceMetricsCollector
{
    private readonly SidecarOptions _options;
    private readonly ILogger<DockerResourceMetricsCollector> _logger;

    public DockerResourceMetricsCollector(
        IOptions<SidecarOptions> options,
        ILogger<DockerResourceMetricsCollector> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ResourceMetrics> CollectAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var handler = new SocketsHttpHandler
            {
                ConnectCallback = async (_, token) =>
                {
                    var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(_options.DockerSocketPath), token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
            };

            using var httpClient = new HttpClient(handler)
            {
                BaseAddress = new Uri("http://docker")
            };

            var containerName = Uri.EscapeDataString(_options.DatabaseContainerName);
            using var response = await httpClient.GetAsync($"/containers/{containerName}/stats?stream=false", cancellationToken);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            return ParseDockerStats(document.RootElement);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to read Docker stats for container {ContainerName}. Falling back to configured CPU/RAM defaults.",
                _options.DatabaseContainerName);

            return new ResourceMetrics(_options.DefaultCpuUsage, _options.DefaultRamUsage);
        }
    }

    private ResourceMetrics ParseDockerStats(JsonElement stats)
    {
        var cpuDelta =
            ReadDouble(stats, "cpu_stats", "cpu_usage", "total_usage") -
            ReadDouble(stats, "precpu_stats", "cpu_usage", "total_usage");

        var systemDelta =
            ReadDouble(stats, "cpu_stats", "system_cpu_usage") -
            ReadDouble(stats, "precpu_stats", "system_cpu_usage");

        var onlineCpus = ReadDouble(stats, "cpu_stats", "online_cpus");
        if (onlineCpus <= 0)
        {
            onlineCpus = CountArrayItems(stats, "cpu_stats", "cpu_usage", "percpu_usage");
        }

        if (onlineCpus <= 0)
        {
            onlineCpus = 1;
        }

        var cpuPercent = cpuDelta > 0 && systemDelta > 0
            ? cpuDelta / systemDelta * onlineCpus * 100
            : 0;

        var memoryUsage = ReadDouble(stats, "memory_stats", "usage");
        var memoryLimit = ReadDouble(stats, "memory_stats", "limit");
        var memoryCache = ReadFirstPositiveDouble(
            stats,
            ["memory_stats", "stats", "total_inactive_file"],
            ["memory_stats", "stats", "inactive_file"],
            ["memory_stats", "stats", "cache"]);

        var memoryUsageWithoutCache = Math.Max(0, memoryUsage - memoryCache);
        var memoryRatio = memoryLimit > 0
            ? memoryUsageWithoutCache / memoryLimit
            : (double)_options.DefaultRamUsage;

        return new ResourceMetrics(
            CpuUsage: Clamp01((decimal)(cpuPercent / 100)),
            RamUsage: Clamp01((decimal)memoryRatio));
    }

    private static decimal Clamp01(decimal value)
    {
        return Math.Clamp(Math.Round(value, 6), 0m, 1m);
    }

    private static double CountArrayItems(JsonElement root, params string[] path)
    {
        return TryReadElement(root, out var element, path) && element.ValueKind == JsonValueKind.Array
            ? element.GetArrayLength()
            : 0;
    }

    private static double ReadDouble(JsonElement root, params string[] path)
    {
        return TryReadElement(root, out var element, path) && element.ValueKind == JsonValueKind.Number
            ? element.GetDouble()
            : 0;
    }

    private static double ReadFirstPositiveDouble(JsonElement root, params string[][] paths)
    {
        foreach (var path in paths)
        {
            var value = ReadDouble(root, path);
            if (value > 0)
            {
                return value;
            }
        }

        return 0;
    }

    private static bool TryReadElement(JsonElement root, out JsonElement element, params string[] path)
    {
        element = root;

        foreach (var segment in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out element))
            {
                return false;
            }
        }

        return true;
    }
}

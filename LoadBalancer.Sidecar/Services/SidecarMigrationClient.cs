using System.Net.Http.Json;
using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;
using LoadBalancer.Sidecar.Configuration;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

public sealed class SidecarMigrationClient : ISidecarMigrationClient
{
    private readonly HttpClient _httpClient;
    private readonly SidecarOptions _options;

    public SidecarMigrationClient(HttpClient httpClient, IOptions<SidecarOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<ShardMetricsInput> GetCurrentMetricsAsync(
        string shardId,
        CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetFromJsonAsync<ShardMetricsInput>(
            BuildUri(shardId, "/internal/metrics/current"),
            cancellationToken);

        return response ?? throw new InvalidOperationException($"Sidecar '{shardId}' returned empty metrics response.");
    }

    public async Task<TenantMigrationImportResponse> ImportAsync(
        string targetShardId,
        TenantMigrationPackageRequest package,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            BuildUri(targetShardId, "/internal/migrations/import"),
            package,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<TenantMigrationImportResponse>(cancellationToken: cancellationToken);
        return result ?? throw new InvalidOperationException($"Sidecar '{targetShardId}' returned empty import response.");
    }

    private Uri BuildUri(string shardId, string path)
    {
        var baseUrl = ResolveBaseUrl(shardId);
        return new Uri(new Uri(baseUrl, UriKind.Absolute), path);
    }

    private string ResolveBaseUrl(string shardId)
    {
        if (_options.ShardSidecarBaseUrls.TryGetValue(shardId, out var configuredUrl) &&
            !string.IsNullOrWhiteSpace(configuredUrl))
        {
            return configuredUrl.TrimEnd('/');
        }

        return $"http://{shardId.Replace("shard-", "shard-sidecar-", StringComparison.OrdinalIgnoreCase)}:8081";
    }
}

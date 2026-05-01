using System.Net.Http.Json;
using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;
using LoadBalancer.Sidecar.Configuration;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

/// <summary>
/// HTTP-клиент для обмена данными между sidecar и сервисом LoadBalancer.
/// </summary>
public sealed class LoadBalancerClient : ILoadBalancerClient
{
    private readonly HttpClient _httpClient;

    public LoadBalancerClient(HttpClient httpClient, IOptions<SidecarOptions> options)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(options.Value.LoadBalancerBaseUrl, UriKind.Absolute);
    }

    public async Task<BatchShardMetricsResponse?> SendShardMetricsAsync(
        ShardMetricsInput metrics,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "/api/metrics/batch",
            new BatchShardMetricsRequest([metrics]),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<BatchShardMetricsResponse>(cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<MigrationPlanResponse>> GetMigrationPlansAsync(CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetFromJsonAsync<List<MigrationPlanResponse>>(
            "/api/migrations/plans",
            cancellationToken);

        return response ?? [];
    }

    public async Task<MigrationPlanResponse?> TryAcquireMigrationPlanLeaseAsync(
        Guid planId,
        string leaseOwner,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            $"/api/migrations/plans/{planId}/lease",
            new AcquireMigrationPlanLeaseRequest(leaseOwner),
            cancellationToken);

        if (response.StatusCode is System.Net.HttpStatusCode.Conflict or System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MigrationPlanResponse>(cancellationToken: cancellationToken);
    }

    public async Task<MigrationCompletionResponse?> CompleteMigrationAsync(
        Guid planId,
        CompleteMigrationRequest request,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            $"/api/migrations/plans/{planId}/complete",
            request,
            cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MigrationCompletionResponse>(cancellationToken: cancellationToken);
    }
}

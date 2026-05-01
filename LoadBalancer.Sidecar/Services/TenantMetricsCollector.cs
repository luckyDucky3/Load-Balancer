using LoadBalancer.Contracts.Requests;
using LoadBalancer.Sidecar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LoadBalancer.Sidecar.Services;

public sealed class TenantMetricsCollector : ITenantMetricsCollector
{
    private readonly SidecarDbContext _dbContext;
    private readonly ILogger<TenantMetricsCollector> _logger;

    public TenantMetricsCollector(
        SidecarDbContext dbContext,
        ILogger<TenantMetricsCollector> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TenantContributionInput>> CollectAsync(CancellationToken cancellationToken)
    {
        var userCounts = await _dbContext.Users
            .AsNoTracking()
            .GroupBy(user => user.TenantId)
            .Select(group => new TenantCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);

        var simCardCounts = await _dbContext.SimCards
            .AsNoTracking()
            .GroupBy(simCard => simCard.TenantId)
            .Select(group => new TenantCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);

        var allTenantIds = userCounts
            .Select(count => count.TenantId)
            .Concat(simCardCounts.Select(count => count.TenantId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (allTenantIds.Length == 0)
        {
            _logger.LogWarning("No tenant data was found in sidecar database.");
            return [];
        }

        var userCountsByTenant = userCounts.ToDictionary(count => count.TenantId, count => count.Count, StringComparer.OrdinalIgnoreCase);
        var simCardCountsByTenant = simCardCounts.ToDictionary(count => count.TenantId, count => count.Count, StringComparer.OrdinalIgnoreCase);

        var totalEntityCount = allTenantIds.Sum(tenantId =>
            userCountsByTenant.GetValueOrDefault(tenantId) +
            simCardCountsByTenant.GetValueOrDefault(tenantId));

        if (totalEntityCount <= 0)
        {
            return [];
        }

        return allTenantIds
            .OrderBy(tenantId => tenantId, StringComparer.OrdinalIgnoreCase)
            .Select(tenantId =>
            {
                var entityCount =
                    userCountsByTenant.GetValueOrDefault(tenantId) +
                    simCardCountsByTenant.GetValueOrDefault(tenantId);

                var share = Math.Round(entityCount / (decimal)totalEntityCount, 6);

                return new TenantContributionInput(
                    TenantId: tenantId,
                    LoadShare: share,
                    RequestShare: share,
                    DataSizeGb: Math.Round(entityCount / 1024m, 6));
            })
            .ToArray();
    }

    private sealed record TenantCount(string TenantId, int Count);
}

using System.Collections.Concurrent;
using LoadBalancer.Abstractions.Repositories;
using LoadBalancer.Domain.Models;

namespace LoadBalancer.Infrastructure.Persistence;

/// <summary>
/// In-memory реализация репозитория снимков метрик шардов.
/// </summary>
public sealed class InMemoryMetricsRepository : IMetricsRepository
{
    private readonly ConcurrentBag<ProcessedShardSnapshot> _storage = new();

    /// <summary>
    /// Сохраняет снимок в памяти процесса.
    /// </summary>
    /// <param name="snapshot">Снимок обработанных метрик шарда.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public Task SaveSnapshotAsync(ProcessedShardSnapshot snapshot, CancellationToken cancellationToken)
    {
        _storage.Add(snapshot);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Возвращает все сохраненные в памяти снимки.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Коллекция снимков шардов.</returns>
    public Task<IReadOnlyCollection<ProcessedShardSnapshot>> GetAllAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyCollection<ProcessedShardSnapshot>>(_storage.ToArray());
    }

    public Task<IReadOnlyList<ProcessedShardSnapshot>> GetLatestByShardIdsAsync(
        IReadOnlyCollection<string> shardIds,
        CancellationToken cancellationToken)
    {
        var requestedShardIds = new HashSet<string>(shardIds, StringComparer.OrdinalIgnoreCase);

        var latestSnapshots = _storage
            .Where(snapshot => requestedShardIds.Contains(snapshot.ShardId))
            .GroupBy(snapshot => snapshot.ShardId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(snapshot => snapshot.CapturedAtUtc).First())
            .ToArray();

        return Task.FromResult<IReadOnlyList<ProcessedShardSnapshot>>(latestSnapshots);
    }
}

using LoadBalancer.Domain.Models;

namespace LoadBalancer.Abstractions.Repositories;

/// <summary>
/// Репозиторий для хранения рассчитанных снимков метрик шардов.
/// </summary>
public interface IMetricsRepository
{
    /// <summary>
    /// Сохраняет обработанный снимок состояния шарда.
    /// </summary>
    /// <param name="snapshot">Рассчитанный снимок с нормализованными метриками и весом шарда.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task SaveSnapshotAsync(ProcessedShardSnapshot snapshot, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает все ранее сохраненные снимки.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Коллекция сохраненных снимков шардов.</returns>
    Task<IReadOnlyCollection<ProcessedShardSnapshot>> GetAllAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ProcessedShardSnapshot>> GetLatestByShardIdsAsync(
        IReadOnlyCollection<string> shardIds,
        CancellationToken cancellationToken);
}

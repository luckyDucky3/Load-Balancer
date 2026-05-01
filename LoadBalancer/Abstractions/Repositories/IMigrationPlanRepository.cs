using LoadBalancer.Contracts.Responses;

namespace LoadBalancer.Abstractions.Repositories;

/// <summary>
/// Репозиторий для хранения планов миграции и их фактической оценки после выполнения.
/// </summary>
public interface IMigrationPlanRepository
{
    /// <summary>
    /// Сохраняет новый план миграции.
    /// </summary>
    /// <param name="plan">План миграции, сформированный на этапе планирования.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task SaveAsync(MigrationPlanResponse plan, CancellationToken cancellationToken);

    /// <summary>
    /// Ищет план миграции по его идентификатору.
    /// </summary>
    /// <param name="planId">Уникальный идентификатор плана.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Найденный план или <see langword="null"/>, если он отсутствует.</returns>
    Task<MigrationPlanResponse?> GetByIdAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>
    /// Обновляет уже существующий план миграции.
    /// </summary>
    /// <param name="plan">Актуальная версия плана, например после добавления оценки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task UpdateAsync(MigrationPlanResponse plan, CancellationToken cancellationToken);

    Task<MigrationPlanResponse?> TryAcquireLeaseAsync(
        Guid planId,
        string leaseOwner,
        DateTime nowUtc,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает все сохраненные планы миграции.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Коллекция всех известных планов миграции.</returns>
    Task<IReadOnlyCollection<MigrationPlanResponse>> GetAllAsync(CancellationToken cancellationToken);
}

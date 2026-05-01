using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;

namespace LoadBalancer.Abstractions.Services;

/// <summary>
/// Сервис бизнес-логики балансировки и оценки миграций между шардами.
/// </summary>
public interface IBalancingService
{
    /// <summary>
    /// Обрабатывает входной батч метрик, пересчитывает состояние шардов и при необходимости строит план миграции.
    /// </summary>
    /// <param name="request">Запрос с набором метрик по шардам.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Итог расчета по батчу, включая рассчитанные веса и, возможно, план миграции.</returns>
    Task<BatchShardMetricsResponse> ProcessBatchAsync(BatchShardMetricsRequest request, CancellationToken cancellationToken);

    Task<BatchShardMetricsResponse?> EvaluateCurrentStateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Завершает ранее созданный план миграции, рассчитывая фактический эффект по метрикам до и после выполнения.
    /// </summary>
    /// <param name="planId">Идентификатор плана миграции.</param>
    /// <param name="request">Фактические метрики до и после переноса клиента.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат оценки миграции или <see langword="null"/>, если завершение невозможно.</returns>
    Task<MigrationCompletionResponse?> CompleteMigrationAsync(Guid planId, CompleteMigrationRequest request, CancellationToken cancellationToken);
}

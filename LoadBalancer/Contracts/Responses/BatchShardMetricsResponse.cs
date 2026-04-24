using LoadBalancer.Domain.Models;

namespace LoadBalancer.Contracts.Responses;

/// <summary>
/// Ответ сервиса после обработки батча метрик.
/// </summary>
/// <param name="CapturedAtUtc">Время формирования ответа.</param>
/// <param name="Tau">Текущее значение верхнего порога дисбаланса.</param>
/// <param name="TauLow">Нижняя граница для адаптируемого порога <c>tau</c>.</param>
/// <param name="CurrentDisbalance">Рассчитанный коэффициент дисбаланса по переданным шардам.</param>
/// <param name="Shards">Список обработанных снимков шардов с нормализованными метриками и весами.</param>
/// <param name="MigrationPlan">План миграции, если дисбаланс потребовал его построения.</param>
public sealed record BatchShardMetricsResponse(
    DateTime CapturedAtUtc,
    decimal Tau,
    decimal TauLow,
    decimal CurrentDisbalance,
    IReadOnlyList<ProcessedShardSnapshot> Shards,
    MigrationPlanResponse? MigrationPlan);

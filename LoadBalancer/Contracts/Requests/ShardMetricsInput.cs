namespace LoadBalancer.Contracts.Requests;

/// <summary>
/// Входная модель метрик одного шарда.
/// </summary>
/// <param name="ShardId">Идентификатор шарда.</param>
/// <param name="CpuUsage">Относительная загрузка CPU.</param>
/// <param name="RamUsage">Относительное использование RAM.</param>
/// <param name="IoUsage">Относительная нагрузка на дисковую подсистему.</param>
/// <param name="RequestLoadRatio">Относительная нагрузка по запросам.</param>
/// <param name="AverageResponseTimeMs">Среднее время отклика шарда в миллисекундах.</param>
/// <param name="CapturedAtUtc">Время, к которому относятся метрики. Если не задано, сервис подставляет текущее UTC-время.</param>
/// <param name="Tenants">Список клиентов, дающих вклад в нагрузку шарда.</param>
public sealed record ShardMetricsInput(
    string ShardId,
    decimal CpuUsage,
    decimal RamUsage,
    decimal IoUsage,
    decimal RequestLoadRatio,
    decimal AverageResponseTimeMs,
    DateTime? CapturedAtUtc,
    IReadOnlyList<TenantContributionInput> Tenants);

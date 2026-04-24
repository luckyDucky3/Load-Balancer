namespace LoadBalancer.Domain.Models;

/// <summary>
/// Обработанный снимок состояния шарда после нормализации метрик и расчета его веса.
/// </summary>
/// <param name="ShardId">Идентификатор шарда.</param>
/// <param name="CapturedAtUtc">Время фиксации состояния шарда.</param>
/// <param name="CpuUsage">Нормализованная загрузка CPU.</param>
/// <param name="RamUsage">Нормализованное использование RAM.</param>
/// <param name="IoUsage">Нормализованная нагрузка на дисковую подсистему.</param>
/// <param name="RequestLoadRatio">Нормализованная нагрузка по запросам.</param>
/// <param name="AverageResponseTimeMs">Среднее время отклика шарда.</param>
/// <param name="Weight">Итоговый вес шарда, рассчитанный по формулам балансировки.</param>
/// <param name="Tenants">Клиенты шарда в обработанном виде с нормализованными долями вклада.</param>
public sealed record ProcessedShardSnapshot(
    string ShardId,
    DateTime CapturedAtUtc,
    decimal CpuUsage,
    decimal RamUsage,
    decimal IoUsage,
    decimal RequestLoadRatio,
    decimal AverageResponseTimeMs,
    decimal Weight,
    IReadOnlyList<TenantContribution> Tenants);

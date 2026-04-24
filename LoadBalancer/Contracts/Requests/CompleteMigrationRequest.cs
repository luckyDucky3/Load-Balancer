namespace LoadBalancer.Contracts.Requests;

/// <summary>
/// Запрос на завершение миграции с передачей фактических метрик до и после переноса клиента.
/// </summary>
/// <param name="BeforeShards">Снимки метрик до выполнения миграции.</param>
/// <param name="AfterShards">Снимки метрик после завершения миграции.</param>
public sealed record CompleteMigrationRequest(
    IReadOnlyList<ShardMetricsInput> BeforeShards,
    IReadOnlyList<ShardMetricsInput> AfterShards);

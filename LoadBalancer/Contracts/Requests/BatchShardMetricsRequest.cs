namespace LoadBalancer.Contracts.Requests;

/// <summary>
/// Запрос на обработку батча метрик по нескольким шардам.
/// </summary>
/// <param name="Shards">Список входных метрик по каждому шарду, участвующему в расчете.</param>
public sealed record BatchShardMetricsRequest(IReadOnlyList<ShardMetricsInput> Shards);

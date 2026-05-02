namespace LoadBalancer.Configuration;

/// <summary>
/// Набор коэффициентов и порогов, используемых в алгоритме балансировки и оценке миграций.
/// </summary>
public sealed class BalancingOptions
{
    /// <summary>
    /// Вес CPU-метрики в формуле расчета итогового веса шарда.
    /// </summary>
    public decimal Alpha { get; init; } = 0.467m;

    /// <summary>
    /// Вес RAM-метрики в формуле расчета итогового веса шарда.
    /// </summary>
    public decimal Beta { get; init; } = 0.140m;

    /// <summary>
    /// Вес IO-метрики в формуле расчета итогового веса шарда.
    /// </summary>
    public decimal Gamma { get; init; } = 0.277m;

    /// <summary>
    /// Вес метрики нагрузки по запросам в формуле расчета итогового веса шарда.
    /// </summary>
    public decimal Delta { get; init; } = 0.116m;

    /// <summary>
    /// Верхний порог дисбаланса, при превышении которого строится план миграции.
    /// </summary>
    public decimal Tau { get; init; } = 0.30m;

    /// <summary>
    /// Нижняя граница для адаптируемого порога <c>tau</c>.
    /// </summary>
    public decimal TauLow { get; init; } = 0.15m;

    public decimal TauHigh { get; init; } = 0.60m;

    /// <summary>
    /// Коэффициент влияния уменьшения дисбаланса в формуле <c>DeltaP</c>.
    /// </summary>
    public decimal K1 { get; init; } = 0.4m;

    /// <summary>
    /// Коэффициент штрафа за стоимость миграции в формуле <c>DeltaP</c>.
    /// </summary>
    public decimal K2 { get; init; } = 0.2m;

    /// <summary>
    /// Порог, по которому итоговый <c>DeltaP</c> считается положительным или отрицательным.
    /// </summary>
    public decimal SuccessThreshold { get; init; } = 0.05m;

    /// <summary>
    /// Шаг изменения порога <c>tau</c> после оценки завершенной миграции.
    /// </summary>
    public decimal TauLearningRate { get; init; } = 0.10m;

    public decimal MinTauAdjustmentStep { get; init; } = 0.002m;

    public decimal MaxTauAdjustmentStep { get; init; } = 0.03m;

    /// <summary>
    /// Коэффициент ожидаемого влияния переноса клиента на вес шарда.
    /// </summary>
    public decimal MigrationImpactFactor { get; init; } = 0.5m;

    /// <summary>
    /// Максимальный ожидаемый размер данных клиента для нормализации стоимости миграции.
    /// </summary>
    public decimal MaxExpectedTenantDataSizeGb { get; init; } = 100m;

    public string[] ExpectedShardIds { get; init; } = ["shard-1", "shard-2", "shard-3"];

    public int EvaluationIntervalSeconds { get; init; } = 1200;

    public int MetricsTtlSeconds { get; init; } = 300;

    public int MigrationPlanLeaseSeconds { get; init; } = 120;
}

namespace LoadBalancer.Domain.Enums;

/// <summary>
/// Исход фактически выполненной миграции по результату расчета <c>DeltaP</c>.
/// </summary>
public enum MigrationOutcome
{
    /// <summary>
    /// Миграция привела к полезному эффекту.
    /// </summary>
    Successful,

    /// <summary>
    /// Миграция не дала выраженного положительного или отрицательного эффекта.
    /// </summary>
    Neutral,

    /// <summary>
    /// Миграция ухудшила итоговый результат.
    /// </summary>
    Failed
}

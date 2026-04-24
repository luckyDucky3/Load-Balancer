using LoadBalancer.Domain.Enums;

namespace LoadBalancer.Contracts.Responses;

/// <summary>
/// Фактическая оценка завершенной миграции.
/// </summary>
/// <param name="EvaluatedAtUtc">Время расчета фактической оценки.</param>
/// <param name="DBeforeMinusAfter">Разница дисбаланса до и после миграции.</param>
/// <param name="TBeforeMinusAfter">Разница среднего времени отклика до и после миграции.</param>
/// <param name="ActualMigrationCost">Фактическая стоимость миграции, использованная в формуле оценки.</param>
/// <param name="DeltaP">Итоговый интегральный эффект миграции.</param>
/// <param name="Outcome">Классификация миграции как успешной, нейтральной или неудачной.</param>
/// <param name="TauBefore">Значение <c>tau</c> до адаптации.</param>
/// <param name="TauAfter">Значение <c>tau</c> после адаптации.</param>
public sealed record MigrationEvaluationResponse(
    DateTime EvaluatedAtUtc,
    decimal DBeforeMinusAfter,
    decimal TBeforeMinusAfter,
    decimal ActualMigrationCost,
    decimal DeltaP,
    MigrationOutcome Outcome,
    decimal TauBefore,
    decimal TauAfter);

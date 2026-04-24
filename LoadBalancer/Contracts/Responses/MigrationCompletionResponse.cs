namespace LoadBalancer.Contracts.Responses;

/// <summary>
/// Ответ на завершение миграции с фактической оценкой ее результата.
/// </summary>
/// <param name="PlanId">Идентификатор оцененного плана миграции.</param>
/// <param name="Evaluation">Фактическая оценка успешности миграции.</param>
public sealed record MigrationCompletionResponse(
    Guid PlanId,
    MigrationEvaluationResponse Evaluation);

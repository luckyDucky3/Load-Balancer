using LoadBalancer.Domain.Enums;

namespace LoadBalancer.Contracts.Responses;

/// <summary>
/// План миграции, сформированный на этапе предварительного анализа метрик.
/// </summary>
/// <param name="PlanId">Уникальный идентификатор плана миграции.</param>
/// <param name="CreatedAtUtc">Время создания плана.</param>
/// <param name="SourceShardId">Идентификатор исходного, наиболее перегруженного шарда.</param>
/// <param name="TargetShardId">Идентификатор целевого, наименее загруженного шарда.</param>
/// <param name="TenantId">Идентификатор клиента-кандидата на перенос.</param>
/// <param name="CurrentDisbalance">Текущее значение дисбаланса на момент построения плана.</param>
/// <param name="TenantLoadShare">Доля нагрузки шарда, создаваемая выбранным клиентом.</param>
/// <param name="TenantRequestShare">Доля запросов шарда, приходящаяся на выбранного клиента.</param>
/// <param name="TenantDataSizeGb">Объем данных выбранного клиента в гигабайтах.</param>
/// <param name="Reason">Текстовое объяснение, почему выбран именно этот кандидат и эта пара шардов.</param>
/// <param name="Evaluation">Фактическая оценка после выполнения миграции, если она уже была рассчитана.</param>
public sealed record MigrationPlanResponse(
    Guid PlanId,
    DateTime CreatedAtUtc,
    string SourceShardId,
    string TargetShardId,
    string TenantId,
    decimal CurrentDisbalance,
    decimal TenantLoadShare,
    decimal TenantRequestShare,
    decimal TenantDataSizeGb,
    string Reason,
    MigrationEvaluationResponse? Evaluation,
    MigrationPlanStatus Status = MigrationPlanStatus.Pending,
    string? LeaseOwner = null,
    DateTime? LeaseExpiresAtUtc = null);

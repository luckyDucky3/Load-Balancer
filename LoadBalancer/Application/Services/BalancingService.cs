using LoadBalancer.Abstractions.Repositories;
using LoadBalancer.Abstractions.Services;
using LoadBalancer.Abstractions.Time;
using LoadBalancer.Configuration;
using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;
using LoadBalancer.Domain.Enums;
using LoadBalancer.Domain.Models;

namespace LoadBalancer.Application.Services;

/// <summary>
/// Основной сервис балансировки, который анализирует метрики шардов, строит план миграции и
/// оценивает ее результат.
/// </summary>
public sealed class BalancingService : IBalancingService
{
    private readonly IMetricsRepository _metricsRepository;
    private readonly IMigrationPlanRepository _migrationPlanRepository;
    private readonly IClock _clock;
    private readonly BalancingOptions _options;
    private readonly object _tauLock = new();
    private decimal _currentTau;

    /// <summary>
    /// Создает экземпляр сервиса балансировки.
    /// </summary>
    /// <param name="metricsRepository">Репозиторий обработанных снимков метрик шардов.</param>
    /// <param name="migrationPlanRepository">Репозиторий планов миграции.</param>
    /// <param name="clock">Источник текущего времени.</param>
    /// <param name="options">Параметры алгоритма балансировки.</param>
    public BalancingService(
        IMetricsRepository metricsRepository,
        IMigrationPlanRepository migrationPlanRepository,
        IClock clock,
        Microsoft.Extensions.Options.IOptions<BalancingOptions> options)
    {
        _metricsRepository = metricsRepository;
        _migrationPlanRepository = migrationPlanRepository;
        _clock = clock;
        _options = options.Value;
        _currentTau = _options.Tau;
    }

    /// <summary>
    /// Обрабатывает входной батч метрик, рассчитывает веса шардов и при необходимости сохраняет план миграции.
    /// </summary>
    /// <param name="request">Запрос с текущими метриками по шардам.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Ответ с состоянием шардов, текущим дисбалансом и, при необходимости, планом миграции.</returns>
    public async Task<BatchShardMetricsResponse> ProcessBatchAsync(
        BatchShardMetricsRequest request,
        CancellationToken cancellationToken)
    {
        var processedShards = request.Shards.Select(CalculateSnapshot).ToList();

        foreach (var snapshot in processedShards)
        {
            await _metricsRepository.SaveSnapshotAsync(snapshot, cancellationToken);
        }

        var currentDisbalance = CalculateDisbalance(processedShards);
        var currentTau = GetCurrentTau();

        return new BatchShardMetricsResponse(
            CapturedAtUtc: _clock.UtcNow,
            Tau: currentTau,
            TauLow: _options.TauLow,
            CurrentDisbalance: currentDisbalance,
            Shards: processedShards,
            MigrationPlan: null);
    }

    public async Task<BatchShardMetricsResponse?> EvaluateCurrentStateAsync(CancellationToken cancellationToken)
    {
        if (_options.ExpectedShardIds.Length == 0)
        {
            return null;
        }

        var latestSnapshots = await _metricsRepository.GetLatestByShardIdsAsync(
            _options.ExpectedShardIds,
            cancellationToken);

        var knownShardIds = latestSnapshots
            .Select(snapshot => snapshot.ShardId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (_options.ExpectedShardIds.Any(expectedShardId => !knownShardIds.Contains(expectedShardId)))
        {
            return null;
        }

        var now = _clock.UtcNow;
        var metricsTtl = TimeSpan.FromSeconds(Math.Max(1, _options.MetricsTtlSeconds));
        if (latestSnapshots.Any(snapshot => now - snapshot.CapturedAtUtc > metricsTtl))
        {
            return null;
        }

        var currentDisbalance = CalculateDisbalance(latestSnapshots);
        var currentTau = GetCurrentTau();
        MigrationPlanResponse? plan = null;

        var existingPlans = await _migrationPlanRepository.GetAllAsync(cancellationToken);
        var hasActivePlan = existingPlans.Any(existingPlan =>
            existingPlan.Status is MigrationPlanStatus.Pending or MigrationPlanStatus.InProgress);

        if (!hasActivePlan && currentDisbalance > currentTau)
        {
            plan = BuildMigrationPlan(latestSnapshots, currentDisbalance);
            if (plan is not null)
            {
                await _migrationPlanRepository.SaveAsync(plan, cancellationToken);
            }
        }

        return new BatchShardMetricsResponse(
            CapturedAtUtc: now,
            Tau: currentTau,
            TauLow: _options.TauLow,
            CurrentDisbalance: currentDisbalance,
            Shards: latestSnapshots,
            MigrationPlan: plan);
    }

    /// <summary>
    /// Завершает миграцию по ранее сохраненному плану и считает фактический эффект по метрикам до и после переноса.
    /// </summary>
    /// <param name="planId">Идентификатор плана миграции.</param>
    /// <param name="request">Фактические метрики до и после миграции.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Результат оценки миграции или <see langword="null"/>, если завершение невозможно.</returns>
    public async Task<MigrationCompletionResponse?> CompleteMigrationAsync(
        Guid planId,
        CompleteMigrationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.BeforeShards.Count == 0 || request.AfterShards.Count == 0)
        {
            return null;
        }

        var plan = await _migrationPlanRepository.GetByIdAsync(planId, cancellationToken);
        if (plan is null || plan.Evaluation is not null || plan.Status != MigrationPlanStatus.InProgress)
        {
            return null;
        }

        var beforeSnapshots = request.BeforeShards.Select(CalculateSnapshot).ToList();
        var afterSnapshots = request.AfterShards.Select(CalculateSnapshot).ToList();

        var disbalanceBefore = CalculateDisbalance(beforeSnapshots);
        var disbalanceAfter = CalculateDisbalance(afterSnapshots);
        var dBeforeMinusAfter = Math.Round(disbalanceBefore - disbalanceAfter, 6);

        var sourceBefore = beforeSnapshots.FirstOrDefault(s => s.ShardId == plan.SourceShardId);
        var targetAfter = afterSnapshots.FirstOrDefault(s => s.ShardId == plan.TargetShardId);

        if (sourceBefore is null || targetAfter is null)
        {
            return null;
        }

        var migrationCost = EstimateMigrationCost(
            new TenantContribution(plan.TenantId, plan.TenantLoadShare, plan.TenantRequestShare, plan.TenantDataSizeGb),
            sourceBefore,
            targetAfter);

        var deltaP =
            _options.K1 * dBeforeMinusAfter -
            _options.K2 * migrationCost;

        var roundedDeltaP = Math.Round(deltaP, 6);
        var outcome = ClassifyOutcome(roundedDeltaP);
        var tauBefore = GetCurrentTau();
        var tauAfter = AdaptTau(tauBefore, outcome, roundedDeltaP);

        var evaluation = new MigrationEvaluationResponse(
            EvaluatedAtUtc: _clock.UtcNow,
            DBeforeMinusAfter: dBeforeMinusAfter,
            ActualMigrationCost: migrationCost,
            DeltaP: roundedDeltaP,
            Outcome: outcome,
            TauBefore: tauBefore,
            TauAfter: tauAfter);

        var updatedPlan = plan with
        {
            Evaluation = evaluation,
            Status = MigrationPlanStatus.Completed,
            LeaseExpiresAtUtc = null
        };
        await _migrationPlanRepository.UpdateAsync(updatedPlan, cancellationToken);

        return new MigrationCompletionResponse(plan.PlanId, evaluation);
    }

    /// <summary>
    /// Нормализует входные метрики шарда и преобразует их во внутренний снимок, пригодный для расчетов.
    /// </summary>
    /// <param name="input">Входная модель метрик шарда.</param>
    /// <returns>Обработанный снимок состояния шарда.</returns>
    private ProcessedShardSnapshot CalculateSnapshot(ShardMetricsInput input)
    {
        static decimal Clamp01(decimal value) => Math.Clamp(value, 0m, 1m);

        var normalizedCpu = Clamp01(input.CpuUsage);
        var normalizedRam = Clamp01(input.RamUsage);
        var normalizedIo = Clamp01(input.IoUsage);
        var normalizedRequests = Clamp01(input.RequestLoadRatio);

        var weight =
            _options.Alpha * normalizedCpu +
            _options.Beta * normalizedRam +
            _options.Gamma * normalizedIo +
            _options.Delta * normalizedRequests;

        var tenantWeights = input.Tenants.Select(t => new TenantContribution(
            t.TenantId,
            Clamp01(t.LoadShare),
            Clamp01(t.RequestShare),
            Clamp01(t.DataSizeGb))).ToList();

        return new ProcessedShardSnapshot(
            ShardId: input.ShardId,
            CapturedAtUtc: input.CapturedAtUtc ?? _clock.UtcNow,
            CpuUsage: normalizedCpu,
            RamUsage: normalizedRam,
            IoUsage: normalizedIo,
            RequestLoadRatio: normalizedRequests,
            Weight: Math.Round(weight, 6),
            Tenants: tenantWeights);
    }

    /// <summary>
    /// Вычисляет коэффициент дисбаланса по списку обработанных шардов.
    /// </summary>
    /// <param name="snapshots">Снимки шардов, участвующие в расчете.</param>
    /// <returns>Значение дисбаланса в диапазоне, зависящем от распределения весов.</returns>
    private decimal CalculateDisbalance(IReadOnlyList<ProcessedShardSnapshot> snapshots)
    {
        if (snapshots.Count == 0)
        {
            return 0m;
        }

        var max = snapshots.Max(s => s.Weight);
        var min = snapshots.Min(s => s.Weight);
        var avg = snapshots.Average(s => s.Weight);

        if (avg <= 0m)
        {
            return 0m;
        }

        return Math.Round((max - min) / avg, 6);
    }

    /// <summary>
    /// Строит предварительный план миграции: выбирает исходный и целевой шарды, а также клиента-кандидата на перенос.
    /// </summary>
    /// <param name="snapshots">Текущие обработанные снимки шардов.</param>
    /// <param name="currentDisbalance">Рассчитанный дисбаланс на момент построения плана.</param>
    /// <returns>План миграции или <see langword="null"/>, если выбрать корректный перенос невозможно.</returns>
    private MigrationPlanResponse? BuildMigrationPlan(
        IReadOnlyList<ProcessedShardSnapshot> snapshots,
        decimal currentDisbalance)
    {
        var sourceShard = snapshots.OrderByDescending(s => s.Weight).First();
        var targetShard = snapshots.OrderBy(s => s.Weight).First();

        if (sourceShard.ShardId == targetShard.ShardId)
        {
            return null;
        }

        var candidateTenant = sourceShard.Tenants
            .OrderByDescending(t => t.LoadShare)
            .ThenByDescending(t => t.RequestShare)
            .FirstOrDefault();

        if (candidateTenant is null)
        {
            return null;
        }

        return new MigrationPlanResponse(
            PlanId: Guid.NewGuid(),
            CreatedAtUtc: _clock.UtcNow,
            SourceShardId: sourceShard.ShardId,
            TargetShardId: targetShard.ShardId,
            TenantId: candidateTenant.TenantId,
            CurrentDisbalance: currentDisbalance,
            TenantLoadShare: candidateTenant.LoadShare,
            TenantRequestShare: candidateTenant.RequestShare,
            TenantDataSizeGb: candidateTenant.DataSizeGb,
            Reason:
            $"Tenant '{candidateTenant.TenantId}' has the highest contribution on shard '{sourceShard.ShardId}'.",
            Evaluation: null);
    }

    /// <summary>
    /// Оценивает стоимость миграции клиента между двумя шардами.
    /// </summary>
    /// <param name="tenant">Клиент, которого планируется или уже выполнили переносить.</param>
    /// <param name="source">Исходный шард.</param>
    /// <param name="target">Целевой шард.</param>
    /// <returns>Нормализованная стоимость миграции в диапазоне от 0 до 1.</returns>
    private decimal EstimateMigrationCost(
        TenantContribution tenant,
        ProcessedShardSnapshot source,
        ProcessedShardSnapshot target)
    {
        var sizeCost = tenant.DataSizeGb / Math.Max(1m, _options.MaxExpectedTenantDataSizeGb);
        var distanceCost = source.ShardId == target.ShardId ? 0m : 0.1m;
        var requestCost = tenant.RequestShare * 0.3m;
        return Math.Round(Math.Clamp(sizeCost + distanceCost + requestCost, 0m, 1m), 6);
    }

    /// <summary>
    /// Классифицирует миграцию по итоговому значению <c>DeltaP</c>.
    /// </summary>
    /// <param name="deltaP">Интегральная оценка эффекта миграции.</param>
    /// <returns>Категория результата миграции.</returns>
    private MigrationOutcome ClassifyOutcome(decimal deltaP)
    {
        if (deltaP > _options.SuccessThreshold)
        {
            return MigrationOutcome.Successful;
        }

        if (deltaP < -_options.SuccessThreshold)
        {
            return MigrationOutcome.Failed;
        }

        return MigrationOutcome.Neutral;
    }

    /// <summary>
    /// Возвращает текущее адаптированное значение порога <c>tau</c>.
    /// </summary>
    /// <returns>Текущее значение порога запуска миграции.</returns>
    private decimal GetCurrentTau()
    {
        lock (_tauLock)
        {
            return _currentTau;
        }
    }

    /// <summary>
    /// Адаптирует порог <c>tau</c> на основании фактического исхода миграции.
    /// </summary>
    /// <param name="tauBefore">Значение порога до адаптации.</param>
    /// <param name="outcome">Классификация результата миграции.</param>
    /// <returns>Новое значение порога после адаптации.</returns>
    private decimal AdaptTau(decimal tauBefore, MigrationOutcome outcome, decimal deltaP)
    {
        var adjustment = Math.Clamp(
            _options.TauLearningRate * Math.Abs(deltaP),
            _options.MinTauAdjustmentStep,
            _options.MaxTauAdjustmentStep);

        var tauAfter = outcome switch
        {
            MigrationOutcome.Successful => tauBefore - adjustment,
            MigrationOutcome.Failed => tauBefore + adjustment,
            _ => tauBefore
        };

        tauAfter = Math.Clamp(tauAfter, _options.TauLow, _options.TauHigh);
        tauAfter = Math.Round(tauAfter, 6);

        lock (_tauLock)
        {
            _currentTau = tauAfter;
        }

        return tauAfter;
    }
}

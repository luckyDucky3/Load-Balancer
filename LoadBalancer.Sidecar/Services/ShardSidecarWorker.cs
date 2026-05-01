using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;
using LoadBalancer.Domain.Enums;
using LoadBalancer.Sidecar.Configuration;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

/// <summary>
/// Основной sidecar-воркер: применяет миграции, публикует метрики и отслеживает планы миграций.
/// </summary>
public sealed class ShardSidecarWorker : BackgroundService
{
    private readonly SidecarOptions _options;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILoadBalancerClient _loadBalancerClient;
    private readonly ILogger<ShardSidecarWorker> _logger;

    public ShardSidecarWorker(
        IOptions<SidecarOptions> options,
        IServiceScopeFactory serviceScopeFactory,
        ILoadBalancerClient loadBalancerClient,
        ILogger<ShardSidecarWorker> logger)
    {
        _options = options.Value;
        _serviceScopeFactory = serviceScopeFactory;
        _loadBalancerClient = loadBalancerClient;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting sidecar for shard {ShardId}.", _options.ShardId);

        // На старте сначала доводим схему БД до актуального состояния.
        using (var scope = _serviceScopeFactory.CreateScope())
        {
            var migrationRunner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();
            await migrationRunner.ApplyPendingMigrationsAsync(stoppingToken);

            var dataSeeder = scope.ServiceProvider.GetRequiredService<IDataSeeder>();
            await dataSeeder.SeedAsync(stoppingToken);
        }

        using var metricsTimer = new PeriodicTimer(TimeSpan.FromSeconds(_options.MetricsIntervalSeconds));
        using var plansTimer = new PeriodicTimer(TimeSpan.FromSeconds(_options.PlansPollIntervalSeconds));

        var metricsLoop = RunMetricsLoopAsync(metricsTimer, stoppingToken);
        var plansLoop = RunPlansLoopAsync(plansTimer, stoppingToken);

        await Task.WhenAll(metricsLoop, plansLoop);
    }

    private async Task RunMetricsLoopAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        // Первая публикация выполняется сразу после старта, без ожидания первого тика.
        await PublishCurrentMetricsAsync(cancellationToken);

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await PublishCurrentMetricsAsync(cancellationToken);
        }
    }

    private async Task RunPlansLoopAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        // Первый опрос планов также выполняется сразу после старта.
        await ProcessPendingPlansAsync(cancellationToken);

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            await ProcessPendingPlansAsync(cancellationToken);
        }
    }

    private async Task PublishCurrentMetricsAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var metricsCollector = scope.ServiceProvider.GetRequiredService<IPostgresMetricsCollector>();
            var metrics = await metricsCollector.CollectAsync(cancellationToken);
            var response = await _loadBalancerClient.SendShardMetricsAsync(metrics, cancellationToken);

            _logger.LogInformation(
                "Published metrics for shard {ShardId}. Current disbalance={Disbalance}, tau={Tau}, planCreated={HasPlan}.",
                _options.ShardId,
                response?.CurrentDisbalance,
                response?.Tau,
                response?.MigrationPlan is not null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to publish metrics for shard {ShardId}. The sidecar will retry on the next interval.",
                _options.ShardId);
        }
    }

    private async Task ProcessPendingPlansAsync(CancellationToken cancellationToken)
    {
        try
        {
            var plans = await _loadBalancerClient.GetMigrationPlansAsync(cancellationToken);
            var now = DateTime.UtcNow;
            var relevantPlans = plans
                .Where(p => p.Evaluation is null &&
                            (p.Status == MigrationPlanStatus.Pending ||
                             (p.Status == MigrationPlanStatus.InProgress &&
                              p.LeaseExpiresAtUtc.GetValueOrDefault() <= now)) &&
                            string.Equals(p.SourceShardId, _options.ShardId, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            foreach (var plan in relevantPlans)
            {
                var leasedPlan = await _loadBalancerClient.TryAcquireMigrationPlanLeaseAsync(
                    plan.PlanId,
                    _options.ShardId,
                    cancellationToken);

                if (leasedPlan is null)
                {
                    continue;
                }

                await HandlePlanAsync(leasedPlan, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to poll migration plans for shard {ShardId}. The sidecar will retry on the next interval.",
                _options.ShardId);
        }
    }

    private async Task HandlePlanAsync(MigrationPlanResponse plan, CancellationToken cancellationToken)
    {
        // Здесь будет реальная логика переноса tenant-данных и отправки completion callback в LoadBalancer.
        _logger.LogInformation(
            """
            Starting migration plan {PlanId} for shard {ShardId}.
            """,
            plan.PlanId,
            _options.ShardId);

        using var scope = _serviceScopeFactory.CreateScope();
        var metricsCollector = scope.ServiceProvider.GetRequiredService<IPostgresMetricsCollector>();
        var exporter = scope.ServiceProvider.GetRequiredService<ITenantMigrationExporter>();
        var cleaner = scope.ServiceProvider.GetRequiredService<ITenantMigrationCleaner>();
        var sidecarMigrationClient = scope.ServiceProvider.GetRequiredService<ISidecarMigrationClient>();

        var sourceBefore = await metricsCollector.CollectAsync(cancellationToken);
        var targetBefore = await sidecarMigrationClient.GetCurrentMetricsAsync(plan.TargetShardId, cancellationToken);

        var package = await exporter.ExportAsync(plan.PlanId, plan.TenantId, cancellationToken);
        if (package.Users.Count == 0 && package.SimCards.Count == 0)
        {
            throw new InvalidOperationException(
                $"Tenant '{plan.TenantId}' has no rows on source shard '{_options.ShardId}'.");
        }

        var importResult = await sidecarMigrationClient.ImportAsync(
            plan.TargetShardId,
            package,
            cancellationToken);

        var cleanupResult = await cleaner.DeleteTenantAsync(plan.TenantId, cancellationToken);

        var sourceAfter = await metricsCollector.CollectAsync(cancellationToken);
        var targetAfter = await sidecarMigrationClient.GetCurrentMetricsAsync(plan.TargetShardId, cancellationToken);

        var completion = await _loadBalancerClient.CompleteMigrationAsync(
            plan.PlanId,
            new CompleteMigrationRequest(
                BeforeShards: [sourceBefore, targetBefore],
                AfterShards: [sourceAfter, targetAfter]),
            cancellationToken);

        if (completion is null)
        {
            throw new InvalidOperationException($"LoadBalancer rejected migration completion for plan '{plan.PlanId}'.");
        }

        _logger.LogInformation(
            """
            Completed migration plan {PlanId}: tenant {TenantId}, imported users={InsertedUsers}/{SkippedUsers}, imported simCards={InsertedSimCards}/{SkippedSimCards}, deleted users={DeletedUsers}, deleted simCards={DeletedSimCards}, outcome={Outcome}.
            """,
            plan.PlanId,
            plan.TenantId,
            importResult.InsertedUsers,
            importResult.SkippedUsers,
            importResult.InsertedSimCards,
            importResult.SkippedSimCards,
            cleanupResult.DeletedUsers,
            cleanupResult.DeletedSimCards,
            completion.Evaluation.Outcome);
    }
}

using LoadBalancer.Abstractions.Repositories;
using LoadBalancer.Abstractions.Services;
using LoadBalancer.Abstractions.Time;
using LoadBalancer.Application.Services;
using LoadBalancer.Configuration;
using LoadBalancer.Contracts.Requests;
using LoadBalancer.Infrastructure.Persistence;
using LoadBalancer.Infrastructure.Time;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<BalancingOptions>(builder.Configuration.GetSection("Balancing"));
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddSingleton<IMetricsRepository, InMemoryMetricsRepository>();
builder.Services.AddSingleton<IMigrationPlanRepository, InMemoryMigrationPlanRepository>();
builder.Services.AddSingleton<IBalancingService, BalancingService>();
builder.Services.AddHostedService<BalancingEvaluationWorker>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }));

app.MapPost("/api/metrics/batch", async (
        [FromBody] BatchShardMetricsRequest request,
        IBalancingService balancingService,
        CancellationToken cancellationToken) =>
    {
        if (request.Shards.Count == 0)
        {
            return Results.BadRequest(new { error = "At least one shard metric payload is required." });
        }

        var response = await balancingService.ProcessBatchAsync(request, cancellationToken);
        return Results.Ok(response);
    })
    .WithName("ProcessMetricsBatch")
    .WithSummary("Принимает метрики шардов, пересчитывает веса и при необходимости сохраняет план миграции.");

app.MapPost("/api/migrations/plans/{planId:guid}/complete", async (
        Guid planId,
        [FromBody] CompleteMigrationRequest request,
        IBalancingService balancingService,
        CancellationToken cancellationToken) =>
    {
        if (request.BeforeShards.Count == 0 || request.AfterShards.Count == 0)
        {
            return Results.BadRequest(new { error = "Both beforeShards and afterShards must contain at least one shard." });
        }

        var response = await balancingService.CompleteMigrationAsync(planId, request, cancellationToken);
        return response is null
            ? Results.NotFound(new { error = $"Migration plan '{planId}' was not found, already evaluated, or has incomplete shard data." })
            : Results.Ok(response);
    })
    .WithName("CompleteMigration")
    .WithSummary("Получает фактические метрики до и после миграции, считает DeltaP и адаптирует tau.");

app.MapPost("/api/migrations/plans/{planId:guid}/lease", async (
        Guid planId,
        [FromBody] AcquireMigrationPlanLeaseRequest request,
        IMigrationPlanRepository repository,
        IClock clock,
        Microsoft.Extensions.Options.IOptions<BalancingOptions> options,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrWhiteSpace(request.LeaseOwner))
        {
            return Results.BadRequest(new { error = "leaseOwner is required." });
        }

        var existingPlan = await repository.GetByIdAsync(planId, cancellationToken);
        if (existingPlan is null)
        {
            return Results.NotFound(new { error = $"Migration plan '{planId}' was not found." });
        }

        var leaseDuration = TimeSpan.FromSeconds(Math.Max(1, options.Value.MigrationPlanLeaseSeconds));
        var leasedPlan = await repository.TryAcquireLeaseAsync(
            planId,
            request.LeaseOwner,
            clock.UtcNow,
            leaseDuration,
            cancellationToken);

        return leasedPlan is null
            ? Results.Conflict(new { error = $"Migration plan '{planId}' cannot be leased in its current state." })
            : Results.Ok(leasedPlan);
    })
    .WithName("AcquireMigrationPlanLease")
    .WithSummary("РџРµСЂРµРІРѕРґРёС‚ РїР»Р°РЅ РјРёРіСЂР°С†РёРё РІ СЂР°Р±РѕС‚Сѓ Рё РІС‹РґР°РµС‚ lease РёСЃРїРѕР»РЅРёС‚РµР»СЋ.");

app.MapGet("/api/migrations/plans", async (IMigrationPlanRepository repository, CancellationToken cancellationToken) =>
    {
        var plans = await repository.GetAllAsync(cancellationToken);
        return Results.Ok(plans.OrderByDescending(p => p.CreatedAtUtc));
    })
    .WithName("GetMigrationPlans")
    .WithSummary("Возвращает сохраненные планы миграции вместе с фактической оценкой, если она уже была рассчитана.");

app.Run();

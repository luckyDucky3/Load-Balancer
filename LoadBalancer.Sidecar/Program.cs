using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Infrastructure.Persistence;
using LoadBalancer.Sidecar.Services;
using LoadBalancer.Contracts.Requests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// Точка входа sidecar-процесса: регистрирует конфигурацию, HTTP-клиент, сервис миграций,
// сборщик метрик PostgreSQL и основной фоновый воркер.
var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<SidecarOptions>()
    .Bind(builder.Configuration.GetSection(SidecarOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddDbContext<SidecarDbContext>((serviceProvider, options) =>
{
    var sidecarOptions = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<SidecarOptions>>().Value;
    options.UseNpgsql(sidecarOptions.ConnectionString);
});

builder.Services.AddHttpClient<ILoadBalancerClient, LoadBalancerClient>();
builder.Services.AddScoped<IMigrationRunner, EfMigrationRunner>();
builder.Services.AddScoped<IDataSeeder, TestDataSeeder>();
builder.Services.AddScoped<ITenantMetricsCollector, TenantMetricsCollector>();
builder.Services.AddScoped<ITenantMigrationExporter, TenantMigrationExporter>();
builder.Services.AddScoped<ITenantMigrationImporter, TenantMigrationImporter>();
builder.Services.AddScoped<ITenantMigrationCleaner, TenantMigrationCleaner>();
builder.Services.AddSingleton<IResourceMetricsCollector, DockerResourceMetricsCollector>();
builder.Services.AddScoped<IPostgresMetricsCollector, PostgresMetricsCollector>();
builder.Services.AddHttpClient<ISidecarMigrationClient, SidecarMigrationClient>();
builder.Services.AddHostedService<ShardSidecarWorker>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }));

app.MapGet("/internal/metrics/current", async (
        IPostgresMetricsCollector metricsCollector,
        CancellationToken cancellationToken) =>
    {
        var metrics = await metricsCollector.CollectAsync(cancellationToken);
        return Results.Ok(metrics);
    })
    .WithName("GetCurrentSidecarMetrics");

app.MapPost("/internal/migrations/export", async (
        [FromBody] ExportTenantMigrationRequest request,
        ITenantMigrationExporter exporter,
        CancellationToken cancellationToken) =>
    {
        if (request.PlanId == Guid.Empty || string.IsNullOrWhiteSpace(request.TenantId))
        {
            return Results.BadRequest(new { error = "planId and tenantId are required." });
        }

        var package = await exporter.ExportAsync(request.PlanId, request.TenantId, cancellationToken);
        return Results.Ok(package);
    })
    .WithName("ExportTenantMigrationPackage");

app.MapPost("/internal/migrations/import", async (
        [FromBody] TenantMigrationPackageRequest package,
        ITenantMigrationImporter importer,
        CancellationToken cancellationToken) =>
    {
        if (package.PlanId == Guid.Empty || string.IsNullOrWhiteSpace(package.TenantId))
        {
            return Results.BadRequest(new { error = "planId and tenantId are required." });
        }

        try
        {
            var result = await importer.ImportAsync(package, cancellationToken);
            return Results.Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return Results.BadRequest(new { error = exception.Message });
        }
    })
    .WithName("ImportTenantMigrationPackage");

await app.RunAsync();

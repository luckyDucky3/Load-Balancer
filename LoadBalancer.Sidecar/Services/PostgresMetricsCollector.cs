using LoadBalancer.Contracts.Requests;
using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Models;
using Microsoft.Extensions.Options;
using Npgsql;

namespace LoadBalancer.Sidecar.Services;

/// <summary>
/// Снимает метрики с PostgreSQL и приводит их к контракту, ожидаемому LoadBalancer.
/// </summary>
public sealed class PostgresMetricsCollector : IPostgresMetricsCollector
{
    private readonly SidecarOptions _options;
    private readonly IResourceMetricsCollector _resourceMetricsCollector;
    private readonly ITenantMetricsCollector _tenantMetricsCollector;
    private readonly ILogger<PostgresMetricsCollector> _logger;

    public PostgresMetricsCollector(
        IOptions<SidecarOptions> options,
        IResourceMetricsCollector resourceMetricsCollector,
        ITenantMetricsCollector tenantMetricsCollector,
        ILogger<PostgresMetricsCollector> logger)
    {
        _options = options.Value;
        _resourceMetricsCollector = resourceMetricsCollector;
        _tenantMetricsCollector = tenantMetricsCollector;
        _logger = logger;
    }

    public async Task<ShardMetricsInput> CollectAsync(CancellationToken cancellationToken)
    {
        var runtimeMetrics = await ReadRuntimeMetricsAsync(cancellationToken);
        var resourceMetrics = await _resourceMetricsCollector.CollectAsync(cancellationToken);
        var tenants = await _tenantMetricsCollector.CollectAsync(cancellationToken);

        // Часть метрик пока берётся из конфигурации: это scaffold, который позже можно заменить
        // реальными значениями CPU/RAM/latency из вашей инфраструктуры мониторинга.
        return new ShardMetricsInput(
            ShardId: _options.ShardId,
            CpuUsage: resourceMetrics.CpuUsage,
            RamUsage: resourceMetrics.RamUsage,
            IoUsage: runtimeMetrics.IoUsage,
            RequestLoadRatio: runtimeMetrics.RequestLoadRatio,
            CapturedAtUtc: DateTime.UtcNow,
            Tenants: tenants);
    }

    private async Task<PostgresShardRuntimeMetrics> ReadRuntimeMetricsAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_options.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        // Базовая эвристика: используем системные представления PostgreSQL как источник
        // приблизительных значений по активным соединениям, IO и размеру базы.
        const string sql = """
            select
                greatest(numbackends, 0) as numbackends,
                greatest(blks_read, 0) as blks_read,
                greatest(blks_hit, 0) as blks_hit,
                pg_database_size(current_database()) as database_size_bytes
            from pg_stat_database
            where datname = current_database();
            """;

        long numBackends = 0;
        long blocksRead = 0;
        long blocksHit = 0;
        long databaseSizeBytes = 0;
        int maxConnections = 100;

        await using (var maxConnectionsCommand = new NpgsqlCommand("show max_connections;", connection))
        {
            var scalar = await maxConnectionsCommand.ExecuteScalarAsync(cancellationToken);
            if (scalar is string rawValue && int.TryParse(rawValue, out var parsedValue))
            {
                maxConnections = Math.Max(1, parsedValue);
            }
        }

        await using (var command = new NpgsqlCommand(sql, connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                numBackends = reader.GetInt64(0);
                blocksRead = reader.GetInt64(1);
                blocksHit = reader.GetInt64(2);
                databaseSizeBytes = reader.GetInt64(3);
            }
        }

        // Нормализуем наблюдаемые значения в диапазон, который ожидает LoadBalancer.
        var requestLoadRatio = Math.Clamp(Math.Round(numBackends / (decimal)maxConnections, 6), 0m, 1m);
        var totalBlocks = blocksRead + blocksHit;
        var ioUsage = totalBlocks == 0
            ? _options.DefaultIoUsage
            : Math.Clamp(Math.Round(blocksRead / (decimal)totalBlocks, 6), 0m, 1m);

        var sizeGb = Math.Round(databaseSizeBytes / 1024m / 1024m / 1024m, 6);

        _logger.LogDebug(
            "Collected PostgreSQL runtime metrics for shard {ShardId}: backends={Backends}, maxConnections={MaxConnections}, sizeGb={SizeGb}.",
            _options.ShardId,
            numBackends,
            maxConnections,
            sizeGb);

        return new PostgresShardRuntimeMetrics(
            RequestLoadRatio: requestLoadRatio,
            IoUsage: ioUsage,
            EstimatedDataSizeGb: sizeGb);
    }
}

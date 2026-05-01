using LoadBalancer.Abstractions.Services;
using LoadBalancer.Configuration;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Application.Services;

public sealed class BalancingEvaluationWorker : BackgroundService
{
    private readonly IBalancingService _balancingService;
    private readonly BalancingOptions _options;
    private readonly ILogger<BalancingEvaluationWorker> _logger;

    public BalancingEvaluationWorker(
        IBalancingService balancingService,
        IOptions<BalancingOptions> options,
        ILogger<BalancingEvaluationWorker> logger)
    {
        _balancingService = balancingService;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.EvaluationIntervalSeconds));

        await EvaluateOnceAsync(stoppingToken);

        using var timer = new PeriodicTimer(interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await EvaluateOnceAsync(stoppingToken);
        }
    }

    private async Task EvaluateOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var response = await _balancingService.EvaluateCurrentStateAsync(cancellationToken);
            if (response is null)
            {
                _logger.LogInformation("Skipping balancing evaluation: not enough fresh shard metrics are available.");
                return;
            }

            _logger.LogInformation(
                "Balancing evaluation completed. Shards={ShardCount}, disbalance={Disbalance}, tau={Tau}, planCreated={PlanCreated}.",
                response.Shards.Count,
                response.CurrentDisbalance,
                response.Tau,
                response.MigrationPlan is not null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Balancing evaluation failed.");
        }
    }
}

using System.Collections.Concurrent;
using LoadBalancer.Abstractions.Repositories;
using LoadBalancer.Contracts.Responses;
using LoadBalancer.Domain.Enums;

namespace LoadBalancer.Infrastructure.Persistence;

/// <summary>
/// In-memory реализация репозитория планов миграции.
/// </summary>
public sealed class InMemoryMigrationPlanRepository : IMigrationPlanRepository
{
    private readonly ConcurrentDictionary<Guid, MigrationPlanResponse> _storage = new();
    private readonly object _leaseLock = new();

    /// <summary>
    /// Сохраняет новый план в памяти процесса.
    /// </summary>
    /// <param name="plan">План миграции.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public Task SaveAsync(MigrationPlanResponse plan, CancellationToken cancellationToken)
    {
        _storage[plan.PlanId] = plan;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Возвращает план по идентификатору.
    /// </summary>
    /// <param name="planId">Идентификатор плана.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Найденный план или <see langword="null"/>.</returns>
    public Task<MigrationPlanResponse?> GetByIdAsync(Guid planId, CancellationToken cancellationToken)
    {
        _storage.TryGetValue(planId, out var plan);
        return Task.FromResult(plan);
    }

    /// <summary>
    /// Обновляет существующий план в памяти процесса.
    /// </summary>
    /// <param name="plan">Актуальная версия плана.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public Task UpdateAsync(MigrationPlanResponse plan, CancellationToken cancellationToken)
    {
        _storage[plan.PlanId] = plan;
        return Task.CompletedTask;
    }

    public Task<MigrationPlanResponse?> TryAcquireLeaseAsync(
        Guid planId,
        string leaseOwner,
        DateTime nowUtc,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        lock (_leaseLock)
        {
            if (!_storage.TryGetValue(planId, out var plan))
            {
                return Task.FromResult<MigrationPlanResponse?>(null);
            }

            var leaseExpired = plan.LeaseExpiresAtUtc is null || plan.LeaseExpiresAtUtc <= nowUtc;
            var canAcquire =
                plan.Status == MigrationPlanStatus.Pending ||
                (plan.Status == MigrationPlanStatus.InProgress && leaseExpired);

            if (!canAcquire || plan.Evaluation is not null)
            {
                return Task.FromResult<MigrationPlanResponse?>(null);
            }

            var updatedPlan = plan with
            {
                Status = MigrationPlanStatus.InProgress,
                LeaseOwner = leaseOwner,
                LeaseExpiresAtUtc = nowUtc.Add(leaseDuration)
            };

            _storage[planId] = updatedPlan;
            return Task.FromResult<MigrationPlanResponse?>(updatedPlan);
        }
    }

    /// <summary>
    /// Возвращает все сохраненные в памяти планы миграции.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Коллекция всех планов миграции.</returns>
    public Task<IReadOnlyCollection<MigrationPlanResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyCollection<MigrationPlanResponse>>(_storage.Values.ToArray());
    }
}

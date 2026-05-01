using LoadBalancer.Sidecar.Infrastructure.Persistence;
using LoadBalancer.Sidecar.Models;
using Microsoft.EntityFrameworkCore;

namespace LoadBalancer.Sidecar.Services;

public sealed class TenantMigrationCleaner : ITenantMigrationCleaner
{
    private readonly SidecarDbContext _dbContext;

    public TenantMigrationCleaner(SidecarDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TenantMigrationCleanupResult> DeleteTenantAsync(
        string tenantId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var deletedSimCards = await _dbContext.SimCards
            .Where(simCard => simCard.TenantId == tenantId)
            .ExecuteDeleteAsync(cancellationToken);

        var deletedUsers = await _dbContext.Users
            .Where(user => user.TenantId == tenantId)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new TenantMigrationCleanupResult(
            TenantId: tenantId,
            DeletedUsers: deletedUsers,
            DeletedSimCards: deletedSimCards);
    }
}

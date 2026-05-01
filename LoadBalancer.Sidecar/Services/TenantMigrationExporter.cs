using LoadBalancer.Contracts.Requests;
using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

public sealed class TenantMigrationExporter : ITenantMigrationExporter
{
    private readonly SidecarDbContext _dbContext;
    private readonly SidecarOptions _options;

    public TenantMigrationExporter(
        SidecarDbContext dbContext,
        IOptions<SidecarOptions> options)
    {
        _dbContext = dbContext;
        _options = options.Value;
    }

    public async Task<TenantMigrationPackageRequest> ExportAsync(
        Guid planId,
        string tenantId,
        CancellationToken cancellationToken)
    {
        var users = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.TenantId == tenantId)
            .OrderBy(user => user.Id)
            .Select(user => new UserMigrationInput(
                user.Id,
                user.TenantId,
                user.FullName,
                user.Email,
                user.PhoneNumber,
                user.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        var simCards = await _dbContext.SimCards
            .AsNoTracking()
            .Where(simCard => simCard.TenantId == tenantId)
            .OrderBy(simCard => simCard.Id)
            .Select(simCard => new SimCardMigrationInput(
                simCard.Id,
                simCard.TenantId,
                simCard.UserId,
                simCard.Iccid,
                simCard.Msisdn,
                simCard.Status,
                simCard.ActivatedAtUtc))
            .ToListAsync(cancellationToken);

        return new TenantMigrationPackageRequest(
            PlanId: planId,
            TenantId: tenantId,
            SourceShardId: _options.ShardId,
            ExportedAtUtc: DateTime.UtcNow,
            Users: users,
            SimCards: simCards);
    }
}

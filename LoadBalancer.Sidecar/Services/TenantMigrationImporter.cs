using LoadBalancer.Contracts.Requests;
using LoadBalancer.Contracts.Responses;
using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Domain.Entities;
using LoadBalancer.Sidecar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

public sealed class TenantMigrationImporter : ITenantMigrationImporter
{
    private readonly SidecarDbContext _dbContext;
    private readonly SidecarOptions _options;

    public TenantMigrationImporter(
        SidecarDbContext dbContext,
        IOptions<SidecarOptions> options)
    {
        _dbContext = dbContext;
        _options = options.Value;
    }

    public async Task<TenantMigrationImportResponse> ImportAsync(
        TenantMigrationPackageRequest package,
        CancellationToken cancellationToken)
    {
        ValidatePackage(package);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var userIds = package.Users.Select(user => user.Id).ToArray();
        var existingUserIds = await _dbContext.Users
            .Where(user => userIds.Contains(user.Id))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        var existingUserIdSet = existingUserIds.ToHashSet();
        var usersToInsert = package.Users
            .Where(user => !existingUserIdSet.Contains(user.Id))
            .Select(user => new User
            {
                Id = user.Id,
                TenantId = user.TenantId,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                CreatedAtUtc = user.CreatedAtUtc
            })
            .ToArray();

        if (usersToInsert.Length > 0)
        {
            await _dbContext.Users.AddRangeAsync(usersToInsert, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var referencedUserIds = package.SimCards
            .Select(simCard => simCard.UserId)
            .Distinct()
            .ToArray();

        var availableUserIds = await _dbContext.Users
            .Where(user => referencedUserIds.Contains(user.Id))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        if (availableUserIds.Count != referencedUserIds.Length)
        {
            throw new InvalidOperationException("Migration package contains sim cards with missing users.");
        }

        var simCardIds = package.SimCards.Select(simCard => simCard.Id).ToArray();
        var existingSimCardIds = await _dbContext.SimCards
            .Where(simCard => simCardIds.Contains(simCard.Id))
            .Select(simCard => simCard.Id)
            .ToListAsync(cancellationToken);

        var existingSimCardIdSet = existingSimCardIds.ToHashSet();
        var simCardsToInsert = package.SimCards
            .Where(simCard => !existingSimCardIdSet.Contains(simCard.Id))
            .Select(simCard => new SimCard
            {
                Id = simCard.Id,
                TenantId = simCard.TenantId,
                UserId = simCard.UserId,
                Iccid = simCard.Iccid,
                Msisdn = simCard.Msisdn,
                Status = simCard.Status,
                ActivatedAtUtc = simCard.ActivatedAtUtc
            })
            .ToArray();

        if (simCardsToInsert.Length > 0)
        {
            await _dbContext.SimCards.AddRangeAsync(simCardsToInsert, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new TenantMigrationImportResponse(
            PlanId: package.PlanId,
            TenantId: package.TenantId,
            SourceShardId: package.SourceShardId,
            TargetShardId: _options.ShardId,
            InsertedUsers: usersToInsert.Length,
            SkippedUsers: package.Users.Count - usersToInsert.Length,
            InsertedSimCards: simCardsToInsert.Length,
            SkippedSimCards: package.SimCards.Count - simCardsToInsert.Length);
    }

    private static void ValidatePackage(TenantMigrationPackageRequest package)
    {
        if (string.IsNullOrWhiteSpace(package.TenantId))
        {
            throw new InvalidOperationException("Migration package tenant id is required.");
        }

        if (package.Users.Any(user => !string.Equals(user.TenantId, package.TenantId, StringComparison.OrdinalIgnoreCase)) ||
            package.SimCards.Any(simCard => !string.Equals(simCard.TenantId, package.TenantId, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Migration package contains rows from another tenant.");
        }
    }
}

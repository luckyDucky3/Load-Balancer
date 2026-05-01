using LoadBalancer.Sidecar.Configuration;
using LoadBalancer.Sidecar.Domain.Entities;
using LoadBalancer.Sidecar.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LoadBalancer.Sidecar.Services;

public sealed class TestDataSeeder : IDataSeeder
{
    private readonly SidecarDbContext _dbContext;
    private readonly SidecarOptions _options;
    private readonly ILogger<TestDataSeeder> _logger;

    public TestDataSeeder(
        SidecarDbContext dbContext,
        IOptions<SidecarOptions> options,
        ILogger<TestDataSeeder> logger)
    {
        _dbContext = dbContext;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await _dbContext.Users.AnyAsync(cancellationToken) ||
            await _dbContext.SimCards.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("Skipping test data seed for shard {ShardId}: data already exists.", _options.ShardId);
            return;
        }

        var tenantPlans = GetTenantPlans(_options.ShardId);
        var users = new List<User>();
        var simCards = new List<SimCard>();
        var now = DateTime.UtcNow;

        foreach (var tenantPlan in tenantPlans)
        {
            var tenantUsers = CreateUsers(tenantPlan, now);
            users.AddRange(tenantUsers);
            simCards.AddRange(CreateSimCards(tenantPlan, tenantUsers, now));
        }

        await _dbContext.Users.AddRangeAsync(users, cancellationToken);
        await _dbContext.SimCards.AddRangeAsync(simCards, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Seeded test data for shard {ShardId}: users={UsersCount}, simCards={SimCardsCount}.",
            _options.ShardId,
            users.Count,
            simCards.Count);
    }

    private static IReadOnlyList<TenantSeedPlan> GetTenantPlans(string shardId)
    {
        return shardId.ToLowerInvariant() switch
        {
            "shard-1" =>
            [
                new TenantSeedPlan("tenant-a", 180, 220),
                new TenantSeedPlan("tenant-b", 40, 50),
                new TenantSeedPlan("tenant-c", 20, 25)
            ],
            "shard-2" =>
            [
                new TenantSeedPlan("tenant-d", 70, 90),
                new TenantSeedPlan("tenant-e", 50, 60),
                new TenantSeedPlan("tenant-f", 30, 35)
            ],
            "shard-3" =>
            [
                new TenantSeedPlan("tenant-g", 25, 30),
                new TenantSeedPlan("tenant-h", 15, 20),
                new TenantSeedPlan("tenant-i", 10, 10)
            ],
            _ =>
            [
                new TenantSeedPlan($"{shardId}-tenant-a", 30, 35),
                new TenantSeedPlan($"{shardId}-tenant-b", 20, 25),
                new TenantSeedPlan($"{shardId}-tenant-c", 10, 10)
            ]
        };
    }

    private static List<User> CreateUsers(TenantSeedPlan tenantPlan, DateTime now)
    {
        var users = new List<User>(tenantPlan.UsersCount);

        for (var index = 1; index <= tenantPlan.UsersCount; index++)
        {
            var userNumber = index.ToString("D4");
            var normalizedTenantId = NormalizeForValue(tenantPlan.TenantId);

            users.Add(new User
            {
                Id = Guid.NewGuid(),
                TenantId = tenantPlan.TenantId,
                FullName = $"{tenantPlan.TenantId} User {userNumber}",
                Email = $"{normalizedTenantId}.user{userNumber}@example.test",
                PhoneNumber = $"+7000{GetTenantNumericSuffix(normalizedTenantId)}{index:D6}",
                CreatedAtUtc = now.AddMinutes(-index)
            });
        }

        return users;
    }

    private static IEnumerable<SimCard> CreateSimCards(
        TenantSeedPlan tenantPlan,
        IReadOnlyList<User> tenantUsers,
        DateTime now)
    {
        var normalizedTenantId = NormalizeForValue(tenantPlan.TenantId);
        var tenantSuffix = GetTenantNumericSuffix(normalizedTenantId);

        for (var index = 1; index <= tenantPlan.SimCardsCount; index++)
        {
            var user = tenantUsers[(index - 1) % tenantUsers.Count];
            var simNumber = index.ToString("D6");

            yield return new SimCard
            {
                Id = Guid.NewGuid(),
                TenantId = tenantPlan.TenantId,
                UserId = user.Id,
                Iccid = $"899900{tenantSuffix}{simNumber}",
                Msisdn = $"+7900{tenantSuffix}{simNumber}",
                Status = index % 7 == 0 ? "blocked" : "active",
                ActivatedAtUtc = now.AddDays(-index)
            };
        }
    }

    private static string NormalizeForValue(string value)
    {
        return new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
    }

    private static string GetTenantNumericSuffix(string normalizedTenantId)
    {
        var hash = normalizedTenantId.Aggregate(0, (current, character) => current + character);
        return (hash % 1000).ToString("D3");
    }

    private sealed record TenantSeedPlan(string TenantId, int UsersCount, int SimCardsCount);
}

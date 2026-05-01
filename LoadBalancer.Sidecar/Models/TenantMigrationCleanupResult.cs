namespace LoadBalancer.Sidecar.Models;

public sealed record TenantMigrationCleanupResult(
    string TenantId,
    int DeletedUsers,
    int DeletedSimCards);

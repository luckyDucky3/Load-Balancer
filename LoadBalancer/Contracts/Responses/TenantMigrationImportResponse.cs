namespace LoadBalancer.Contracts.Responses;

public sealed record TenantMigrationImportResponse(
    Guid PlanId,
    string TenantId,
    string SourceShardId,
    string TargetShardId,
    int InsertedUsers,
    int SkippedUsers,
    int InsertedSimCards,
    int SkippedSimCards);

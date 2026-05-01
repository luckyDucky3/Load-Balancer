namespace LoadBalancer.Contracts.Requests;

public sealed record ExportTenantMigrationRequest(
    Guid PlanId,
    string TenantId);

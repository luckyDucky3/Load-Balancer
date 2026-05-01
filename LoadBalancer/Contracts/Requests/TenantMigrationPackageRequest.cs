namespace LoadBalancer.Contracts.Requests;

public sealed record TenantMigrationPackageRequest(
    Guid PlanId,
    string TenantId,
    string SourceShardId,
    DateTime ExportedAtUtc,
    IReadOnlyList<UserMigrationInput> Users,
    IReadOnlyList<SimCardMigrationInput> SimCards);

public sealed record UserMigrationInput(
    Guid Id,
    string TenantId,
    string FullName,
    string? Email,
    string? PhoneNumber,
    DateTime CreatedAtUtc);

public sealed record SimCardMigrationInput(
    Guid Id,
    string TenantId,
    Guid UserId,
    string Iccid,
    string Msisdn,
    string Status,
    DateTime? ActivatedAtUtc);

namespace LoadBalancer.Sidecar.Domain.Entities;

public sealed class SimCard
{
    public Guid Id { get; set; }

    public string TenantId { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public string Iccid { get; set; } = string.Empty;

    public string Msisdn { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime? ActivatedAtUtc { get; set; }

    public User User { get; set; } = null!;
}

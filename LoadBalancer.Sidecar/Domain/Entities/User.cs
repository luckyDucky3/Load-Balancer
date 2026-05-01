namespace LoadBalancer.Sidecar.Domain.Entities;

public sealed class User
{
    public Guid Id { get; set; }

    public string TenantId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? PhoneNumber { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<SimCard> SimCards { get; set; } = new List<SimCard>();
}

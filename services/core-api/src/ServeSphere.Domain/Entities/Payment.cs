namespace ServeSphere.Domain.Entities;

public sealed class Payment : TenantScopedEntity
{
    public Guid OrderId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string? ProviderReference { get; set; }

    public string Status { get; set; } = "pending";

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "AED";

    public Order Order { get; set; } = null!;
}

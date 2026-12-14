namespace ServeSphere.Domain.Entities;

public sealed class OrderItem : TenantScopedEntity
{
    public Guid OrderId { get; set; }

    public Guid MenuItemId { get; set; }

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }

    public string Currency { get; set; } = "AED";

    public Order Order { get; set; } = null!;

    public MenuItem MenuItem { get; set; } = null!;
}

using ServeSphere.Domain.Enums;

namespace ServeSphere.Domain.Entities;

public sealed class Order : TenantScopedEntity
{
    public Guid BranchId { get; set; }

    public Guid? CustomerUserId { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public string IdempotencyKey { get; set; } = string.Empty;

    public string? RequestHash { get; set; }

    public string? Notes { get; set; }

    public decimal TotalAmount { get; set; }

    public string Currency { get; set; } = "AED";

    public User? CustomerUser { get; set; }

    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

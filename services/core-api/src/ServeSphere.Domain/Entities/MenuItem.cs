namespace ServeSphere.Domain.Entities;

public sealed class MenuItem : TenantScopedEntity
{
    public Guid CategoryId { get; set; }

    public string NameEn { get; set; } = string.Empty;

    public string NameAr { get; set; } = string.Empty;

    public string? DescriptionEn { get; set; }

    public string? DescriptionAr { get; set; }

    public decimal Price { get; set; }

    public string Currency { get; set; } = "AED";

    public bool IsAvailable { get; set; } = true;
}

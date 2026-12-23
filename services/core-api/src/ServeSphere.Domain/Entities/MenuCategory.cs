namespace ServeSphere.Domain.Entities;

public sealed class MenuCategory : TenantScopedEntity
{
    public Guid BranchId { get; set; }

    public string NameEn { get; set; } = string.Empty;

    public string NameAr { get; set; } = string.Empty;

    public string? DescriptionEn { get; set; }

    public string? DescriptionAr { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

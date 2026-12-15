namespace ServeSphere.Domain.Entities;

public sealed class Role : TenantScopedEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }
}

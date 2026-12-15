namespace ServeSphere.Domain.Entities;

public sealed class Branch : TenantScopedEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Address { get; set; }

    public string Timezone { get; set; } = "Asia/Dubai";

    public bool IsActive { get; set; } = true;
}

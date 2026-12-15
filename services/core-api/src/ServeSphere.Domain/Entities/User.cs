namespace ServeSphere.Domain.Entities;

public sealed class User : TenantScopedEntity
{
    public string Email { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? PasswordHash { get; set; }

    public bool IsActive { get; set; } = true;
}

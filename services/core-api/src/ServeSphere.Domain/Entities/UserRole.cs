namespace ServeSphere.Domain.Entities;

public sealed class UserRole : TenantScopedEntity
{
    public Guid UserId { get; set; }

    public Guid RoleId { get; set; }
}

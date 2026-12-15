namespace ServeSphere.Application;

public interface ITenantProvider
{
    Guid? TenantId { get; }
}

public interface ITenantSelection
{
    void SetTenantId(Guid tenantId);
}

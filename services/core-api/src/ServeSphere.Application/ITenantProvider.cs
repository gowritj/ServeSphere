namespace ServeSphere.Application;

public interface ITenantProvider
{
    Guid TenantId { get; }
}

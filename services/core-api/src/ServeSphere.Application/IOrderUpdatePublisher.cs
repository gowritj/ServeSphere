namespace ServeSphere.Application;

public sealed record OrderUpdated(Guid OrderId, Guid BranchId, string Status);

public interface IOrderUpdatePublisher
{
    Task PublishAsync(Guid tenantId, OrderUpdated update);
}

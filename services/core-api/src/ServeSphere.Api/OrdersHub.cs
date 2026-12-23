using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ServeSphere.Application;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Api;

public sealed class OrdersHub(AppDbContext db) : Hub
{
    internal const string Route = "/hubs/orders";
    private Guid TenantId => Guid.Parse(Context.User!.FindFirst("tenant_id")!.Value);
    private bool IsStaff => Context.User!.IsInRole("Staff") || Context.User.IsInRole("Manager")
        || Context.User.IsInRole("Owner");

    internal static string Staff(Guid tenant) => $"tenant:{tenant:D}:staff";
    internal static string Branch(Guid tenant, Guid branch) => $"tenant:{tenant:D}:branch:{branch:D}";
    internal static string OrderGroup(Guid order) => $"order:{order:D}";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"tenant:{TenantId:D}");
        if (IsStaff)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Staff(TenantId));
        }
        await base.OnConnectedAsync();
    }

    public async Task JoinBranch(Guid branchId)
    {
        var tenant = TenantId;
        if (!IsStaff || !await db.Branches.AnyAsync(b => b.TenantId == tenant && b.Id == branchId,
                Context.ConnectionAborted))
        {
            throw new HubException("Branch access denied.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, Branch(tenant, branchId));
        // Switch from the full staff feed to selected branches to avoid duplicate updates.
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, Staff(tenant));
    }

    public async Task JoinOrder(Guid orderId)
    {
        var tenant = TenantId;
        if (!Context.User!.IsInRole("Customer") || !Guid.TryParse(Context.User.FindFirst("sub")?.Value, out var user)
            || !await db.Orders.AnyAsync(o => o.TenantId == tenant && o.Id == orderId && o.CustomerUserId == user,
                Context.ConnectionAborted))
        {
            throw new HubException("Order access denied.");
        }

        // Order IDs are globally unique primary keys. Membership requires tenant and owner.
        await Groups.AddToGroupAsync(Context.ConnectionId, OrderGroup(orderId));
    }
}

internal sealed class SignalROrderUpdatePublisher(
    IHubContext<OrdersHub> hub, ILogger<SignalROrderUpdatePublisher> logger) : IOrderUpdatePublisher
{
    public async Task PublishAsync(Guid tenantId, OrderUpdated update)
    {
        // All customers also join the tenant group. Never broadcast orders to that group.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await hub.Clients.Groups([OrdersHub.Staff(tenantId), OrdersHub.Branch(tenantId, update.BranchId),
                OrdersHub.OrderGroup(update.OrderId)]).SendAsync("OrderUpdated", update, timeout.Token);
        }
        catch (Exception error)
        {
            // The database commit already succeeded.
            logger.LogWarning(error, "Could not broadcast order {OrderId} for tenant {TenantId}", update.OrderId, tenantId);
        }
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using ServeSphere.Application;

namespace ServeSphere.IntegrationTests;

public sealed partial class OrderEndpointsTests
{
    private static readonly Guid BranchB = Guid.Parse("22222222-2222-2222-2222-222222222203");

    private HubConnection ConnectOrders(HttpClient client, Channel<OrderUpdated> updates)
    {
        var socket = _factory.Server.CreateWebSocketClient();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter;
        var connection = new HubConnectionBuilder()
            .WithUrl($"http://localhost/hubs/orders?access_token={token}", options =>
            {
                options.SkipNegotiation = true;
                options.Transports = HttpTransportType.WebSockets;
                options.WebSocketFactory = async (context, ct) => await socket.ConnectAsync(context.Uri, ct);
            }).Build();
        connection.On<OrderUpdated>("OrderUpdated", update => { updates.Writer.TryWrite(update); });
        return connection;
    }

    private static async Task<Guid> PlaceAsync(HttpClient client, Guid branch, Guid item)
    {
        using var response = await PostOrderAsync(client, Guid.NewGuid().ToString(), new
        {
            branchId = branch, items = new[] { new { menuItemId = item, quantity = 1 } }
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task<OrderUpdated> NextAsync(Channel<OrderUpdated> channel) =>
        channel.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task StaffReceiveOnlyLocalOrdersAndCanSubscribeOnlyToLocalBranches()
    {
        using var staff = CreateClient(CustomerA, TenantA, "Staff");
        using var foreign = CreateClient(CustomerB, TenantB, "Staff");
        var events = Channel.CreateUnbounded<OrderUpdated>();
        await using var hub = ConnectOrders(staff, events);
        await hub.StartAsync();
        await Assert.ThrowsAsync<HubException>(() => hub.InvokeAsync("JoinBranch", BranchB));

        // The local event is a delivery barrier for the earlier foreign write.
        await PlaceAsync(foreign, BranchB, Guid.Parse("22222222-2222-2222-2222-222222222205"));
        var id = await PlaceAsync(staff, BranchA, MenuItemA);
        Assert.Equal(new OrderUpdated(id, BranchA, "pending"), await NextAsync(events));
        await hub.InvokeAsync("JoinBranch", BranchA);
        using var confirmed = await staff.PatchAsJsonAsync($"/orders/{id}/status", new { status = "confirmed" });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal(new OrderUpdated(id, BranchA, "confirmed"), await NextAsync(events));
    }

    [Fact]
    public async Task CustomerReceivesOnlySubscribedOwnedOrders()
    {
        using var customer = CreateClient(CustomerA, TenantA, "Customer");
        using var other = await CreateGuestAsync();
        using var staff = CreateClient(CustomerA, TenantA, "Staff");
        var events = Channel.CreateUnbounded<OrderUpdated>();
        await using var hub = ConnectOrders(customer, events);
        await hub.StartAsync();
        await Assert.ThrowsAsync<HubException>(() => hub.InvokeAsync("JoinBranch", BranchA));
        var otherId = await PlaceAsync(other, BranchA, MenuItemA);
        await Assert.ThrowsAsync<HubException>(() => hub.InvokeAsync("JoinOrder", otherId));
        var id = await PlaceAsync(customer, BranchA, MenuItemA);
        await hub.InvokeAsync("JoinOrder", id);
        foreach (var order in new[] { otherId, id })
        {
            using var response = await staff.PatchAsJsonAsync($"/orders/{order}/status", new { status = "confirmed" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        Assert.Equal(new OrderUpdated(id, BranchA, "confirmed"), await NextAsync(events));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task HubRefusesMissingOrInvalidJwt(string? token)
    {
        using var client = _factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        }
        using var response = await client.PostAsync("/hubs/orders/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

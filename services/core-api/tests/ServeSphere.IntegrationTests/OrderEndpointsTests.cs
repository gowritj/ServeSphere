using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ServeSphere.Application.Authentication;
using ServeSphere.Domain.Entities;

namespace ServeSphere.IntegrationTests;

public sealed partial class OrderEndpointsTests : IClassFixture<PostgreSqlRlsFixture>, IDisposable
{
    private const string SigningKey = "integration-test-jwt-signing-key-with-32-bytes";
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid CustomerA = Guid.Parse("11111111-1111-1111-1111-111111111101");
    private static readonly Guid CustomerB = Guid.Parse("22222222-2222-2222-2222-222222222201");
    private static readonly Guid BranchA = Guid.Parse("11111111-1111-1111-1111-111111111103");
    private static readonly Guid MenuItemA = Guid.Parse("11111111-1111-1111-1111-111111111105");

    private readonly WebApplicationFactory<Program> _factory;

    public OrderEndpointsTests(PostgreSqlRlsFixture fixture)
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Default"] = fixture.ApplicationConnectionString,
                        ["Jwt:Key"] = SigningKey
                    });
                });
            });
    }

    [Fact]
    public async Task OrderCreationUsesServerPricesAndIdempotencyRequestHash()
    {
        using var client = CreateClient(CustomerA, TenantA, "Customer");
        const string key = "order-create-same-request";
        var request = new
        {
            branchId = BranchA,
            items = new[] { new { menuItemId = MenuItemA, quantity = 2, price = 0m } },
            notes = "No onions"
        };

        var created = await PostOrderAsync(client, key, request);
        var replay = await PostOrderAsync(client, key, request);
        var conflict = await PostOrderAsync(client, key, new
        {
            branchId = BranchA,
            items = new[] { new { menuItemId = MenuItemA, quantity = 3 } },
            notes = "No onions"
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);

        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        using var replayBody = JsonDocument.Parse(await replay.Content.ReadAsStringAsync());
        var createdOrder = createdBody.RootElement;
        var replayOrder = replayBody.RootElement;
        Assert.Equal(createdOrder.GetProperty("id").GetGuid(), replayOrder.GetProperty("id").GetGuid());
        Assert.Equal(25.00m, createdOrder.GetProperty("totalAmount").GetDecimal());
        Assert.Equal("No onions", createdOrder.GetProperty("notes").GetString());
        var line = Assert.Single(createdOrder.GetProperty("items").EnumerateArray());
        Assert.Equal(12.50m, line.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(25.00m, line.GetProperty("lineTotal").GetDecimal());
        Assert.Equal("Item A", line.GetProperty("nameEn").GetString());
        Assert.Equal("A Arabic", line.GetProperty("nameAr").GetString());
    }

    [Fact]
    public async Task ConcurrentRequestsWithSameKeyCreateOnlyOneOrder()
    {
        using var client = CreateClient(CustomerA, TenantA, "Customer");
        const string key = "order-create-concurrent";
        var request = new
        {
            branchId = BranchA,
            items = new[] { new { menuItemId = MenuItemA, quantity = 1 } },
            notes = (string?)null
        };

        var responses = await Task.WhenAll(
            PostOrderAsync(client, key, request),
            PostOrderAsync(client, key, request));

        Assert.All(responses, response =>
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.OK }));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var ids = new List<Guid>();
        foreach (var response in responses)
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            ids.Add(body.RootElement.GetProperty("id").GetGuid());
        }
        Assert.Single(ids.Distinct());
    }

    [Fact]
    public async Task CustomerCannotAccessAnotherTenantsOrderAndCannotSkipStatus()
    {
        using var customerA = CreateClient(CustomerA, TenantA, "Customer");
        using var customerB = CreateClient(CustomerB, TenantB, "Customer");
        const string key = "order-cross-tenant-access";

        var created = await PostOrderAsync(customerA, key, new
        {
            branchId = BranchA,
            items = new[] { new { menuItemId = MenuItemA, quantity = 1 } }
        });
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var orderId = body.RootElement.GetProperty("id").GetGuid();

        var foreignRead = await customerB.GetAsync($"/orders/{orderId}");
        var invalidTransition = await customerA.PatchAsJsonAsync(
            $"/orders/{orderId}/status",
            new { status = "preparing" });

        Assert.Equal(HttpStatusCode.NotFound, foreignRead.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, invalidTransition.StatusCode);
        Assert.Equal("application/problem+json", invalidTransition.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CustomerOrderListingIsLimitedToTheirOwnOrders()
    {
        using var client = CreateClient(CustomerA, TenantA, "Customer");
        await PostOrderAsync(client, "order-customer-list-one", new
        {
            branchId = BranchA,
            items = new[] { new { menuItemId = MenuItemA, quantity = 1 } }
        });

        var response = await client.GetFromJsonAsync<JsonElement>("/orders");

        Assert.True(response.GetProperty("totalCount").GetInt32() >= 1);
        Assert.All(response.GetProperty("items").EnumerateArray(), order =>
            Assert.Equal(CustomerA, order.GetProperty("customerUserId").GetGuid()));
    }

    [Fact]
    public async Task GuestsCannotReadOrCancelAnotherCustomersOrderInTheSameTenant()
    {
        using var first = await CreateGuestAsync();
        using var second = await CreateGuestAsync();
        var request = new { branchId = BranchA, items = new[] { new { menuItemId = MenuItemA, quantity = 1 } } };
        using var created = await PostOrderAsync(first, "guest-order", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var order = await created.Content.ReadFromJsonAsync<JsonElement>();
        var path = $"/orders/{order.GetProperty("id").GetGuid()}";
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostOrderAsync(second, "guest-order", request)).StatusCode);
        var cancel = new { status = "cancelled" };
        Assert.Equal(HttpStatusCode.NotFound, (await second.PatchAsJsonAsync(path + "/status", cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.PatchAsJsonAsync(path + "/status", cancel)).StatusCode);
    }

    [Fact]
    public async Task StaffCanCancelAfterConfirmationButCustomerCannot()
    {
        using var customer = CreateClient(CustomerA, TenantA, "Customer");
        using var staff = CreateClient(CustomerA, TenantA, "Staff");
        using var created = await PostOrderAsync(customer, "staff-cancel", new
        {
            branchId = BranchA,
            items = new[] { new { menuItemId = MenuItemA, quantity = 1 } }
        });
        var order = await created.Content.ReadFromJsonAsync<JsonElement>();
        var path = $"/orders/{order.GetProperty("id").GetGuid()}/status";
        var cancel = new { status = "cancelled" };
        Assert.Equal(HttpStatusCode.Conflict, (await staff.PatchAsJsonAsync(path, new { status = "ready" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PatchAsJsonAsync(path, new { status = "confirmed" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await customer.PatchAsJsonAsync(path, cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PatchAsJsonAsync(path, cancel)).StatusCode);
    }

    [Fact]
    public async Task GuestRequestsAreRateLimited()
    {
        using var client = _factory.CreateClient();
        for (var i = 0; i <= 10; i++)
        {
            using var response = await client.PostAsJsonAsync("/auth/guest", new { tenantSlug = "missing" });
            Assert.Equal(i < 10 ? HttpStatusCode.NotFound : HttpStatusCode.TooManyRequests, response.StatusCode);
        }
    }

    private async Task<HttpClient> CreateGuestAsync()
    {
        var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/auth/guest", new { tenantSlug = "tenant-a" });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    public void Dispose() => _factory.Dispose();

    private HttpClient CreateClient(Guid userId, Guid tenantId, string role)
    {
        var token = new JwtTokenService(SigningKey)
            .CreateAccessToken(new User { Id = userId, TenantId = tenantId }, [role]);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        return client;
    }

    private static async Task<HttpResponseMessage> PostOrderAsync(HttpClient client, string key, object request)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/orders")
        {
            Content = JsonContent.Create(request)
        };
        message.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(message);
    }
}

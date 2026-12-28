using StackExchange.Redis;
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

public sealed class MenuEndpointsTests :
    IClassFixture<PostgreSqlRlsFixture>,
    IClassFixture<RedisCacheFixture>,
    IDisposable
{
    private const string SigningKey = "integration-test-jwt-signing-key-with-32-bytes";
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TenantAItemId = Guid.Parse("11111111-1111-1111-1111-111111111105");
    private static readonly Guid TenantBItemId = Guid.Parse("22222222-2222-2222-2222-222222222205");
    private static readonly Guid TenantACategoryId = Guid.Parse("11111111-1111-1111-1111-111111111104");
    private static readonly Guid TenantBCategoryId = Guid.Parse("22222222-2222-2222-2222-222222222204");
    private static readonly Guid TenantABranchId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    private static readonly Guid StaffUserId = Guid.Parse("11111111-1111-1111-1111-111111111210");
    private static readonly Guid OwnerUserId = Guid.Parse("11111111-1111-1111-1111-111111111101");
    private static readonly Guid TenantBOwnerUserId = Guid.Parse("22222222-2222-2222-2222-222222222201");

    private readonly RedisCacheFixture _redis;
    private readonly WebApplicationFactory<Program> _factory;

    public MenuEndpointsTests(PostgreSqlRlsFixture fixture, RedisCacheFixture redisFixture)
    {
        _redis = redisFixture;
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Default"] = fixture.ApplicationConnectionString,
                        ["Jwt:Key"] = SigningKey,
                        ["Redis:Host"] = redisFixture.Host,
                        ["Redis:Port"] = redisFixture.Port.ToString(),
                        ["Redis:Password"] = null
                    });
                });
            });
    }

    [Fact]
    public async Task MenuEndpointsRequireAuthentication()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/menu/categories");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task StaffCanReadButCannotWriteMenuItems()
    {
        using var client = CreateAuthenticatedClient(StaffUserId, TenantA, "Staff");

        var read = await client.GetAsync("/menu/items?page=1&pageSize=10");
        var write = await client.PostAsJsonAsync("/menu/items", ValidItemRequest());
        var categoryWrite = await client.PostAsJsonAsync("/menu/categories", new
        {
            branchId = TenantABranchId,
            nameEn = "Staff category",
            nameAr = "قسم الموظفين"
        });

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, categoryWrite.StatusCode);
    }

    [Fact]
    public async Task TenantCannotReadUpdateOrDeleteAnotherTenantsMenuItem()
    {
        using var client = CreateAuthenticatedClient(OwnerUserId, TenantA, "Owner");

        var list = await client.GetFromJsonAsync<JsonElement>("/menu/items?page=1&pageSize=10");
        var read = await client.GetAsync($"/menu/items/{TenantBItemId}");
        var update = await client.PutAsJsonAsync($"/menu/items/{TenantBItemId}", ValidItemRequest());
        var delete = await client.DeleteAsync($"/menu/items/{TenantBItemId}");

        Assert.DoesNotContain(
            list.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == TenantBItemId);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task MenuAdminCanCreateAndValidateMenuItems()
    {
        using var client = CreateAuthenticatedClient(OwnerUserId, TenantA, "Owner");

        var invalid = await client.PostAsJsonAsync("/menu/items", new
        {
            categoryId = TenantACategoryId,
            nameEn = "",
            nameAr = "",
            price = -1
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);

        var created = await client.PostAsJsonAsync("/menu/items", ValidItemRequest());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("AED", body.RootElement.GetProperty("currency").GetString());
        Assert.False(body.RootElement.TryGetProperty("tenantId", out _));
    }

    [Fact]
    public async Task MenuCategoriesCanBeCreatedUpdatedAndDeleted()
    {
        using var client = CreateAuthenticatedClient(OwnerUserId, TenantA, "Owner");
        var category = new
        {
            branchId = TenantABranchId,
            nameEn = "Desserts",
            descriptionAr = "حلويات طازجة",
            nameAr = "حلويات",
            sortOrder = 20,
            isActive = true
        };

        var created = await client.PostAsJsonAsync("/menu/categories", category);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        var categoryResponse = await created.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = categoryResponse.GetProperty("id").GetGuid();
        var categories = await client.GetFromJsonAsync<JsonElement>("/menu/categories");
        var saved = categories.EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == categoryId);
        Assert.Equal("حلويات طازجة", saved.GetProperty("descriptionAr").GetString());
        var branches = await client.GetFromJsonAsync<JsonElement>("/menu/branches");
        Assert.Equal(TenantABranchId, Assert.Single(branches.EnumerateArray()).GetProperty("id").GetGuid());

        var updated = await client.PutAsJsonAsync($"/menu/categories/{categoryId}", new
        {
            branchId = TenantABranchId,
            nameEn = "Sweets",
            nameAr = "حلويات",
            sortOrder = 21,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var deleted = await client.DeleteAsync($"/menu/categories/{categoryId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task CachedMenuIsTenantScopedAndMenuWritesAreVisibleImmediately()
    {
        using var tenantAClient = CreateAuthenticatedClient(OwnerUserId, TenantA, "Owner");
        using var tenantBClient = CreateAuthenticatedClient(TenantBOwnerUserId, TenantB, "Owner");

        var tenantAItems = await tenantAClient.GetFromJsonAsync<JsonElement>("/menu/items?page=1&pageSize=10");
        var tenantAItemsCached = await tenantAClient.GetFromJsonAsync<JsonElement>("/menu/items?page=1&pageSize=10");
        var tenantBItems = await tenantBClient.GetFromJsonAsync<JsonElement>("/menu/items?page=1&pageSize=10");
        Assert.Equal("Item A", tenantAItems.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == TenantAItemId)
            .GetProperty("nameEn").GetString());
        Assert.Equal("Item A", tenantAItemsCached.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == TenantAItemId)
            .GetProperty("nameEn").GetString());
        Assert.Equal("Item B", tenantBItems.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == TenantBItemId)
            .GetProperty("nameEn").GetString());

        var tenantACategories = await tenantAClient.GetFromJsonAsync<JsonElement>("/menu/categories");
        var tenantBCategories = await tenantBClient.GetFromJsonAsync<JsonElement>("/menu/categories");
        Assert.Equal("Category A", tenantACategories.EnumerateArray()
            .Single(category => category.GetProperty("id").GetGuid() == TenantACategoryId)
            .GetProperty("nameEn").GetString());
        Assert.Equal("Category B", tenantBCategories.EnumerateArray()
            .Single(category => category.GetProperty("id").GetGuid() == TenantBCategoryId)
            .GetProperty("nameEn").GetString());

        // Observe the actual container so a database-only fallback cannot pass this test.
        using var connection = await ConnectionMultiplexer.ConnectAsync(
            new ConfigurationOptions { EndPoints = { { _redis.Host, _redis.Port } } });
        var redis = connection.GetDatabase();
        async Task<string> Version(Guid tenant) =>
            (string?)await redis.HashGetAsync($"t:{tenant:D}:menu:version", "data") ?? "0";

        var versionA = await Version(TenantA);
        var versionB = await Version(TenantB);
        foreach (var (tenant, version) in new[] { (TenantA, versionA), (TenantB, versionB) })
        {
            foreach (var resource in new[] { "categories", "items:all:1:10" })
            {
                var key = $"t:{tenant:D}:menu:{resource}:v:{version}";
                Assert.True(await redis.HashExistsAsync(key, "data"), key);
                Assert.InRange(await redis.KeyTimeToLiveAsync(key) ?? TimeSpan.Zero,
                    TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(30));
            }
        }
        Assert.DoesNotContain(tenantBItems.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == TenantAItemId);
        Assert.DoesNotContain(tenantBCategories.EnumerateArray(),
            category => category.GetProperty("id").GetGuid() == TenantACategoryId);

        var updated = await tenantAClient.PutAsJsonAsync(
            $"/menu/items/{TenantAItemId}",
            new
            {
                categoryId = TenantACategoryId,
                nameEn = "Updated after cache",
                nameAr = "تحديث",
                descriptionEn = "Updated description",
                descriptionAr = "وصف محدث",
                price = 14.25m,
                isAvailable = true
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        Assert.NotEqual(versionA, await Version(TenantA));
        Assert.Equal(versionB, await Version(TenantB));
        var refreshedTenantAItems = await tenantAClient.GetFromJsonAsync<JsonElement>("/menu/items?page=1&pageSize=10");
        var refreshedTenantBItems = await tenantBClient.GetFromJsonAsync<JsonElement>("/menu/items?page=1&pageSize=10");
        Assert.Equal("Updated after cache", refreshedTenantAItems.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == TenantAItemId)
            .GetProperty("nameEn").GetString());
        Assert.Equal("Item B", refreshedTenantBItems.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == TenantBItemId)
            .GetProperty("nameEn").GetString());
    }

    [Fact]
    public async Task MenuReadsAndWritesWorkWhenRedisIsUnreachable()
    {
        using var offline = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Redis:Host"] = "127.0.0.1",
                    ["Redis:Port"] = "1"
                })));
        using var client = offline.CreateClient();
        using var owner = CreateAuthenticatedClient(OwnerUserId, TenantA, "Owner");
        client.DefaultRequestHeaders.Authorization = owner.DefaultRequestHeaders.Authorization;
        var categories = await client.GetFromJsonAsync<JsonElement>("/menu/categories");
        Assert.Contains(categories.EnumerateArray(), c => c.GetProperty("id").GetGuid() == TenantACategoryId);
        using var response = await client.PostAsJsonAsync("/menu/items", ValidItemRequest());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = await client.GetFromJsonAsync<JsonElement>("/menu/items");
        Assert.Contains(items.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == created.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task BrowseOnlyOwnBranchesAndFilteredMenus()
    {
        // Use the same application host for all four principals.
        foreach (var role in new[] { "Customer", "Staff", "Manager", "Owner" })
        {
            await AssertBranchIsolationAsync(role);
        }
    }

    private async Task AssertBranchIsolationAsync(string role)
    {
        using var client = CreateAuthenticatedClient(OwnerUserId, TenantA, role);
        var branches = await client.GetFromJsonAsync<JsonElement>("/branches");
        Assert.Equal(TenantABranchId, Assert.Single(branches.EnumerateArray()).GetProperty("id").GetGuid());
        var local = await client.GetFromJsonAsync<JsonElement>($"/menu/categories?branchId={TenantABranchId}");
        Assert.Contains(local.EnumerateArray(), c => c.GetProperty("id").GetGuid() == TenantACategoryId);
        var items = await client.GetFromJsonAsync<JsonElement>($"/menu/items?branchId={TenantABranchId}");
        Assert.Contains(items.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == TenantAItemId);

        const string foreign = "22222222-2222-2222-2222-222222222203";
        using var other = CreateAuthenticatedClient(TenantBOwnerUserId, TenantB, role);
        var warm = await other.GetFromJsonAsync<JsonElement>($"/menu/items?branchId={foreign}");
        Assert.Contains(warm.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == TenantBItemId);
        var categories = await client.GetFromJsonAsync<JsonElement>($"/menu/categories?branchId={foreign}");
        Assert.Empty(categories.EnumerateArray());
        var page = await client.GetFromJsonAsync<JsonElement>($"/menu/items?branchId={foreign}");
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task CustomerCannotWriteMenu()
    {
        using var client = CreateAuthenticatedClient(OwnerUserId, TenantA, "Customer");
        foreach (var (path, id) in new[] { ("/menu/items", TenantAItemId), ("/menu/categories", TenantACategoryId) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path, new {})).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"{path}/{id}", new {})).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"{path}/{id}")).StatusCode);
        }
    }

    public void Dispose() => _factory.Dispose();

    private HttpClient CreateAuthenticatedClient(Guid userId, Guid tenantId, string role)
    {
        var token = new JwtTokenService(SigningKey)
            .CreateAccessToken(new User { Id = userId, TenantId = tenantId }, [role]);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        return client;
    }

    private static object ValidItemRequest() => new
    {
        categoryId = TenantACategoryId,
        nameEn = "New Item",
        nameAr = "عنصر جديد",
        descriptionEn = "English description",
        descriptionAr = "وصف عربي",
        price = 3.50m,
        isAvailable = true
    };
}

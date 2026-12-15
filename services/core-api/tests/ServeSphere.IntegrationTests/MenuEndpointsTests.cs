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

public sealed class MenuEndpointsTests : IClassFixture<PostgreSqlRlsFixture>, IDisposable
{
    private const string SigningKey = "integration-test-jwt-signing-key-with-32-bytes";
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantBItemId = Guid.Parse("22222222-2222-2222-2222-222222222205");
    private static readonly Guid TenantACategoryId = Guid.Parse("11111111-1111-1111-1111-111111111104");
    private static readonly Guid TenantABranchId = Guid.Parse("11111111-1111-1111-1111-111111111103");
    private static readonly Guid StaffUserId = Guid.Parse("11111111-1111-1111-1111-111111111210");
    private static readonly Guid OwnerUserId = Guid.Parse("11111111-1111-1111-1111-111111111101");

    private readonly WebApplicationFactory<Program> _factory;

    public MenuEndpointsTests(PostgreSqlRlsFixture fixture)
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
            nameAr = "حلويات",
            sortOrder = 20,
            isActive = true
        };

        var created = await client.PostAsJsonAsync("/menu/categories", category);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        var categoryResponse = await created.Content.ReadFromJsonAsync<JsonElement>();
        var categoryId = categoryResponse.GetProperty("id").GetGuid();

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

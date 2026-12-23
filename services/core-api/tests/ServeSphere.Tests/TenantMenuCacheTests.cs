using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ServeSphere.Api;

namespace ServeSphere.Tests;

public sealed class TenantMenuCacheTests
{
    [Fact]
    public async Task CachedPagesAreTenantScopedAndTenantInvalidationRefreshesData()
    {
        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();
        using var serviceProvider = services.BuildServiceProvider();
        var distributedCache = serviceProvider.GetRequiredService<IDistributedCache>();
        var menuCache = new TenantMenuCache(distributedCache, NullLogger<TenantMenuCache>.Instance);
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantALoads = 0;

        Task<PagedResult<string>> LoadTenantA(CancellationToken _) =>
            Task.FromResult(new PagedResult<string>([$"tenant-a-{++tenantALoads}"], 1, 20, 1));

        Task<PagedResult<string>> LoadTenantB(CancellationToken _) =>
            Task.FromResult(new PagedResult<string>(["tenant-b"], 1, 20, 1));

        var initialTenantA = await menuCache.GetOrCreateAsync(
            tenantA, "items:all:1:20", LoadTenantA, CancellationToken.None);
        var cachedTenantA = await menuCache.GetOrCreateAsync(
            tenantA, "items:all:1:20", LoadTenantA, CancellationToken.None);
        var tenantBPage = await menuCache.GetOrCreateAsync(
            tenantB, "items:all:1:20", LoadTenantB, CancellationToken.None);

        Assert.Equal("tenant-a-1", Assert.Single(initialTenantA.Items));
        Assert.Equal("tenant-a-1", Assert.Single(cachedTenantA.Items));
        Assert.Equal("tenant-b", Assert.Single(tenantBPage.Items));
        Assert.Equal(1, tenantALoads);

        await menuCache.InvalidateTenantAsync(tenantA, CancellationToken.None);
        var refreshedTenantA = await menuCache.GetOrCreateAsync(
            tenantA, "items:all:1:20", LoadTenantA, CancellationToken.None);

        Assert.Equal("tenant-a-2", Assert.Single(refreshedTenantA.Items));
    }
}

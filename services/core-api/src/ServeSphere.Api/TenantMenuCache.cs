using System.Net.Sockets;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;

namespace ServeSphere.Api;

public sealed class TenantMenuCache(
    IDistributedCache distributedCache,
    ILogger<TenantMenuCache> logger)
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan VersionLifetime = TimeSpan.FromMinutes(5);

    public async Task<T> GetOrCreateAsync<T>(
        Guid tenantId,
        string resourceKey,
        Func<CancellationToken, Task<T>> load,
        CancellationToken cancellationToken)
    {
        var versionKey = VersionKey(tenantId);
        string version;
        try
        {
            version = await distributedCache.GetStringAsync(versionKey, cancellationToken) ?? "0";
        }
        catch (Exception exception) when (IsRedisUnavailable(exception))
        {
            logger.LogWarning(exception, "Redis menu cache is unavailable for tenant {TenantId}; loading from the database.", tenantId);
            return await load(cancellationToken);
        }

        var cacheKey = $"t:{tenantId:D}:menu:{resourceKey}:v:{version}";
        try
        {
            var cachedValue = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
            if (cachedValue is not null)
            {
                var result = JsonSerializer.Deserialize<T>(cachedValue);
                if (result is not null)
                {
                    return result;
                }

                logger.LogWarning("Redis menu cache entry {CacheKey} was empty or invalid; loading from the database.", cacheKey);
            }
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Redis menu cache entry {CacheKey} could not be deserialized; loading from the database.", cacheKey);
        }
        catch (Exception exception) when (IsRedisUnavailable(exception))
        {
            logger.LogWarning(exception, "Redis menu cache is unavailable for tenant {TenantId}; loading from the database.", tenantId);
            return await load(cancellationToken);
        }

        var value = await load(cancellationToken);
        try
        {
            await distributedCache.SetStringAsync(
                cacheKey,
                JsonSerializer.Serialize(value),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheLifetime },
                cancellationToken);
        }
        catch (Exception exception) when (IsRedisUnavailable(exception))
        {
            logger.LogWarning(exception, "Redis menu cache is unavailable for tenant {TenantId}; returning the database result.", tenantId);
        }

        return value;
    }

    public async Task InvalidateTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        try
        {
            await distributedCache.SetStringAsync(
                VersionKey(tenantId),
                Guid.NewGuid().ToString("N"),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = VersionLifetime },
                cancellationToken);
        }
        catch (Exception exception) when (IsRedisUnavailable(exception))
        {
            logger.LogWarning(exception, "Could not invalidate menu cache for tenant {TenantId}; cached entries will expire shortly.", tenantId);
        }
    }

    private static string VersionKey(Guid tenantId) => $"t:{tenantId:D}:menu:version";

    private static bool IsRedisUnavailable(Exception exception) =>
        exception is RedisException or SocketException or TimeoutException or IOException
        || exception.InnerException is not null && IsRedisUnavailable(exception.InnerException);
}

using Testcontainers.Redis;

namespace ServeSphere.IntegrationTests;

public sealed class RedisCacheFixture : IAsyncLifetime
{
    private readonly RedisContainer _container = new RedisBuilder("redis:7-alpine")
        .Build();

    public string Host => _container.Hostname;

    public int Port => _container.GetMappedPublicPort(6379);

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

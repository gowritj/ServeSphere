using Microsoft.EntityFrameworkCore;
using Npgsql;
using ServeSphere.Application;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.IntegrationTests;

public sealed class TenantRowLevelSecurityTests(PostgreSqlRlsFixture fixture)
    : IClassFixture<PostgreSqlRlsFixture>
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task TenantCannotReadRowsOwnedByAnotherTenant()
    {
        await using var dataSource = NpgsqlDataSource.Create(fixture.ApplicationConnectionString);
        await using var context = CreateContext(dataSource, TenantA);

        var visibleEmails = await context.Users
            .AsNoTracking()
            .Select(user => user.Email)
            .OrderBy(email => email)
            .ToArrayAsync();

        Assert.Equal(new[] { "staff-a@example.test", "user-a@example.test" }, visibleEmails);
    }

    [Fact]
    public async Task TenantContextDoesNotLeakAcrossRequestsOnTheSamePooledConnection()
    {
        await using var dataSource = NpgsqlDataSource.Create(fixture.ApplicationConnectionString);

        var tenantAResult = await ReadTenantUsersAsync(dataSource, TenantA);

        await using (var anonymousContext = CreateContext(dataSource, null))
        {
            await anonymousContext.Database.OpenConnectionAsync();
            await Assert.ThrowsAsync<PostgresException>(
                () => anonymousContext.Users.AsNoTracking().CountAsync());
        }

        var tenantBResult = await ReadTenantUsersAsync(dataSource, TenantB);

        Assert.Equal(tenantAResult.BackendPid, tenantBResult.BackendPid);
        Assert.Equal(new[] { "staff-a@example.test", "user-a@example.test" }, tenantAResult.Emails);
        Assert.Equal(new[] { "user-b@example.test" }, tenantBResult.Emails);
    }

    private static async Task<(int BackendPid, string[] Emails)> ReadTenantUsersAsync(
        NpgsqlDataSource dataSource,
        Guid tenantId)
    {
        await using var context = CreateContext(dataSource, tenantId);
        await context.Database.OpenConnectionAsync();

        var backendPid = await context.Database
            .SqlQueryRaw<int>("SELECT pg_backend_pid() AS \"Value\"")
            .SingleAsync();
        var emails = await context.Users
            .AsNoTracking()
            .Select(user => user.Email)
            .OrderBy(email => email)
            .ToArrayAsync();

        return (backendPid, emails);
    }

    private static AppDbContext CreateContext(NpgsqlDataSource dataSource, Guid? tenantId)
    {
        var tenantProvider = new FixedTenantProvider(tenantId);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(dataSource)
            .AddInterceptors(new TenantConnectionInterceptor(tenantProvider))
            .Options;

        return new AppDbContext(options);
    }

    private sealed class FixedTenantProvider(Guid? tenantId) : ITenantProvider
    {
        public Guid? TenantId => tenantId;
    }
}

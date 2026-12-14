using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ServeSphere.Domain.Enums;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        dataSourceBuilder.MapEnum<OrderStatus>("order_status");

        services.AddSingleton(dataSourceBuilder.Build());
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options
                .UseNpgsql(serviceProvider.GetRequiredService<NpgsqlDataSource>())
                .AddInterceptors(serviceProvider.GetRequiredService<TenantConnectionInterceptor>());
        });

        return services;
    }
}

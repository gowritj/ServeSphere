using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ServeSphere.Application.Authentication;
using ServeSphere.Infrastructure.Authentication;
using ServeSphere.Domain.Enums;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(serviceProvider =>
        {
            var connectionString = serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Default")
                ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");
            var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
            dataSourceBuilder.MapEnum<OrderStatus>("order_status");
            return dataSourceBuilder.Build();
        });
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options
                .UseNpgsql(serviceProvider.GetRequiredService<NpgsqlDataSource>())
                .AddInterceptors(serviceProvider.GetRequiredService<TenantConnectionInterceptor>());
        });

        return services;
    }
}

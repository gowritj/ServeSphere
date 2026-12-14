using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ServeSphere.Application;

namespace ServeSphere.Infrastructure.Persistence;

public sealed class TenantConnectionInterceptor(ITenantProvider tenantProvider) : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        base.ConnectionOpened(connection, eventData);
        SetTenant(connection);
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
        await SetTenantAsync(connection, cancellationToken);
    }

    private void SetTenant(DbConnection connection)
    {
        using var command = CreateTenantCommand(connection);
        command.ExecuteScalar();
    }

    private async Task SetTenantAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = CreateTenantCommand(connection);
        await command.ExecuteScalarAsync(cancellationToken);
    }

    private DbCommand CreateTenantCommand(DbConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.current_tenant', @tenant_id, false);";

        var tenantIdParameter = command.CreateParameter();
        tenantIdParameter.ParameterName = "tenant_id";
        tenantIdParameter.Value = tenantProvider.TenantId.ToString("D");
        command.Parameters.Add(tenantIdParameter);

        return command;
    }
}

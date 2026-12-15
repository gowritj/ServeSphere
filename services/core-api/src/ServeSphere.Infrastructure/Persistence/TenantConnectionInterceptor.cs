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

    public override InterceptionResult ConnectionClosing(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
    {
        ResetTenant(connection);
        return base.ConnectionClosing(connection, eventData, result);
    }

    public override async ValueTask<InterceptionResult> ConnectionClosingAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
    {
        await ResetTenantAsync(connection, CancellationToken.None);
        return await base.ConnectionClosingAsync(connection, eventData, result);
    }

    private void SetTenant(DbConnection connection)
    {
        if (tenantProvider.TenantId is { } tenantId)
        {
            using var command = CreateTenantCommand(connection, tenantId.ToString("D"));
            command.ExecuteScalar();
        }
    }

    private async Task SetTenantAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        if (tenantProvider.TenantId is { } tenantId)
        {
            await using var command = CreateTenantCommand(connection, tenantId.ToString("D"));
            await command.ExecuteScalarAsync(cancellationToken);
        }
    }

    private void ResetTenant(DbConnection connection)
    {
        using var command = CreateTenantCommand(connection, string.Empty);
        command.ExecuteScalar();
    }

    private async Task ResetTenantAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = CreateTenantCommand(connection, string.Empty);
        await command.ExecuteScalarAsync(cancellationToken);
    }

    private static DbCommand CreateTenantCommand(DbConnection connection, string tenantId)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT set_config('app.current_tenant', @tenant_id, false);";

        var tenantIdParameter = command.CreateParameter();
        tenantIdParameter.ParameterName = "tenant_id";
        tenantIdParameter.Value = tenantId;
        command.Parameters.Add(tenantIdParameter);

        return command;
    }
}

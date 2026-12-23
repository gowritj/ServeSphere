using Npgsql;
using Testcontainers.PostgreSql;

namespace ServeSphere.IntegrationTests;

public sealed class PostgreSqlRlsFixture : IAsyncLifetime
{
    private const string ApplicationPassword = "integration-test-password";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("servesphere")
        .WithUsername("postgres")
        .WithPassword("postgres-test-password")
        .Build();

    public string ApplicationConnectionString =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Username = "app_user",
            Password = ApplicationPassword,
            MaxPoolSize = 20
        }.ConnectionString;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var schemaPath = Path.Combine(AppContext.BaseDirectory, "db", "001_init.sql");
        await ExecuteAsSuperuserAsync(await File.ReadAllTextAsync(schemaPath));
        await ExecuteAsSuperuserAsync(
            $"CREATE ROLE app_user LOGIN PASSWORD '{ApplicationPassword}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOBYPASSRLS;" +
            "GRANT USAGE ON SCHEMA public TO app_user;" +
            "GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO app_user;" +
            "GRANT USAGE ON TYPE public.order_status TO app_user;");
        var authMigrationPath = Path.Combine(AppContext.BaseDirectory, "db", "002_auth.sql");
        await ExecuteAsSuperuserAsync(await File.ReadAllTextAsync(authMigrationPath));
        var ordersMigrationPath = Path.Combine(AppContext.BaseDirectory, "db", "003_orders.sql");
        await ExecuteAsSuperuserAsync(await File.ReadAllTextAsync(ordersMigrationPath));
        var descriptions = Path.Combine(AppContext.BaseDirectory, "db", "004_category_descriptions.sql");
        await ExecuteAsSuperuserAsync(await File.ReadAllTextAsync(descriptions));
        await ExecuteAsSuperuserAsync(
            """
            INSERT INTO public.tenants (tenant_id, name, slug)
            VALUES
                ('11111111-1111-1111-1111-111111111111', 'Tenant A', 'tenant-a'),
                ('22222222-2222-2222-2222-222222222222', 'Tenant B', 'tenant-b');

            INSERT INTO public.users (id, tenant_id, email, display_name)
            VALUES
                ('11111111-1111-1111-1111-111111111101', '11111111-1111-1111-1111-111111111111', 'user-a@example.test', 'User A'),
                ('11111111-1111-1111-1111-111111111210', '11111111-1111-1111-1111-111111111111', 'staff-a@example.test', 'Staff A'),
                ('22222222-2222-2222-2222-222222222201', '22222222-2222-2222-2222-222222222222', 'user-b@example.test', 'User B');

            INSERT INTO public.roles (id, tenant_id, name)
            VALUES
                ('11111111-1111-1111-1111-111111111102', '11111111-1111-1111-1111-111111111111', 'Owner'),
                ('11111111-1111-1111-1111-111111111211', '11111111-1111-1111-1111-111111111111', 'Staff'),
                ('22222222-2222-2222-2222-222222222202', '22222222-2222-2222-2222-222222222222', 'Owner');

            INSERT INTO public.user_roles (id, tenant_id, user_id, role_id)
            VALUES
                ('11111111-1111-1111-1111-111111111109', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111101', '11111111-1111-1111-1111-111111111102'),
                ('11111111-1111-1111-1111-111111111212', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111210', '11111111-1111-1111-1111-111111111211'),
                ('22222222-2222-2222-2222-222222222209', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222201', '22222222-2222-2222-2222-222222222202');

            INSERT INTO public.branches (id, tenant_id, name)
            VALUES
                ('11111111-1111-1111-1111-111111111103', '11111111-1111-1111-1111-111111111111', 'Branch A'),
                ('22222222-2222-2222-2222-222222222203', '22222222-2222-2222-2222-222222222222', 'Branch B');

            INSERT INTO public.menu_categories (id, tenant_id, branch_id, name_en, name_ar)
            VALUES
                ('11111111-1111-1111-1111-111111111104', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111103', 'Category A', 'A Arabic'),
                ('22222222-2222-2222-2222-222222222204', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222203', 'Category B', 'B Arabic');

            INSERT INTO public.menu_items (
                id, tenant_id, category_id, name_en, name_ar, description_en, description_ar, price
            )
            VALUES
                ('11111111-1111-1111-1111-111111111105', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111104', 'Item A', 'A Arabic', 'Tenant A item', 'A description', 12.50),
                ('22222222-2222-2222-2222-222222222205', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222204', 'Item B', 'B Arabic', 'Tenant B item', 'B description', 15.00);
            """);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    private async Task ExecuteAsSuperuserAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

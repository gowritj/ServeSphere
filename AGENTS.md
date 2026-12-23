# ServeSphere

ServeSphere is a multi-tenant restaurant ordering platform for UAE restaurants.

## Monorepo layout

- `apps/mobile` uses Flutter and supports English and Arabic with RTL layout.
- `apps/admin-web` uses React and TypeScript.
- `services/core-api` uses ASP.NET Core on .NET 10. Its Clean Architecture layers are Domain, Application, Infrastructure and Api. Tests live in `services/core-api/tests/`.
- `infra/docker` and `infra/terraform` contain infrastructure configuration.

## Rules for coding agents

1. **Tenant isolation.** Use a shared PostgreSQL schema with `tenant_id` on every tenant table. Enforce Row-Level Security (RLS) via `current_setting('app.current_tenant')`. The API must connect as the non-superuser role `app_user`. Never connect as a superuser because superusers bypass RLS. Always derive the tenant from the JWT `tenant_id` claim. Never accept it from a request body, query string or client-controlled header.
2. **Migrations.** For every new tenant table, enable RLS, define policies with both `USING` and `WITH CHECK`, and include a `GRANT` to `app_user` in the same migration. Apply `services/core-api/db/00N_*.sql` migrations manually as the superuser.
3. **Secrets.** Never hardcode secrets. Store local secrets in `dotnet user-secrets` and the gitignored `infra/docker/.env`. Production code must fail fast when a required setting is missing.
4. **Test integrity.** Never delete, skip or weaken a test to make it pass. Tenant-isolation tests must use a non-superuser database role.
5. **Tenant-scoped resources.** Scope caches, queues and SignalR groups by tenant. Include the tenant ID in every cache key and group name.
6. **Money and localization.** Use `decimal` for money and PostgreSQL `numeric(12,2)`. The currency is AED. Use `_en` and `_ar` fields for menu text and ensure Arabic round-trips correctly.
7. **Verification.** After every change, run `dotnet build` and `dotnet test` from `services/core-api`. Report the exact summary line for each. Integration tests use Testcontainers and require Docker. If Docker is unavailable, say so and never claim the integration tests passed.
8. **Working tree.** Do not commit or push. Leave changes in the working tree. Keep changes small and explain each file you changed.
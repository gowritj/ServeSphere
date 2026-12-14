-- Run with psql as a PostgreSQL superuser after applying ../001_init.sql.
\set ON_ERROR_STOP on

-- Use a test-only password and keep the application role unable to bypass RLS.
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'app_user') THEN
        CREATE ROLE app_user
            LOGIN
            PASSWORD 'change_me'
            NOSUPERUSER
            NOCREATEDB
            NOCREATEROLE
            NOINHERIT
            NOBYPASSRLS;
    END IF;
END
$$;

ALTER ROLE app_user
    WITH LOGIN
    PASSWORD 'change_me'
    NOSUPERUSER
    NOCREATEDB
    NOCREATEROLE
    NOINHERIT
    NOBYPASSRLS;

GRANT USAGE ON SCHEMA public TO app_user;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO app_user;
GRANT USAGE ON TYPE public.order_status TO app_user;
GRANT EXECUTE ON FUNCTION public.set_updated_at() TO app_user;

BEGIN;

-- Fixed tenant and row UUIDs make the tests repeatable and easy to inspect.
INSERT INTO public.tenants (tenant_id, name, slug)
VALUES
    ('11111111-1111-1111-1111-111111111111', 'Tenant A', 'rls-tenant-a'),
    ('22222222-2222-2222-2222-222222222222', 'Tenant B', 'rls-tenant-b')
ON CONFLICT DO NOTHING;

INSERT INTO public.users (id, tenant_id, email, display_name, is_active)
VALUES
    ('11111111-1111-1111-1111-111111111101', '11111111-1111-1111-1111-111111111111', 'user-a@example.test', 'User A', true),
    ('22222222-2222-2222-2222-222222222201', '22222222-2222-2222-2222-222222222222', 'user-b@example.test', 'User B', true)
ON CONFLICT DO NOTHING;

INSERT INTO public.roles (id, tenant_id, name, description)
VALUES
    ('11111111-1111-1111-1111-111111111102', '11111111-1111-1111-1111-111111111111', 'manager', 'RLS test role'),
    ('22222222-2222-2222-2222-222222222202', '22222222-2222-2222-2222-222222222222', 'manager', 'RLS test role')
ON CONFLICT DO NOTHING;

INSERT INTO public.user_roles (id, tenant_id, user_id, role_id)
VALUES
    ('11111111-1111-1111-1111-111111111109', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111101', '11111111-1111-1111-1111-111111111102'),
    ('22222222-2222-2222-2222-222222222209', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222201', '22222222-2222-2222-2222-222222222202')
ON CONFLICT DO NOTHING;

-- Branch rows satisfy the category and order foreign keys.
INSERT INTO public.branches (id, tenant_id, name, address, timezone, is_active)
VALUES
    ('11111111-1111-1111-1111-111111111103', '11111111-1111-1111-1111-111111111111', 'Branch A', 'Test address A', 'Asia/Dubai', true),
    ('22222222-2222-2222-2222-222222222203', '22222222-2222-2222-2222-222222222222', 'Branch B', 'Test address B', 'Asia/Dubai', true)
ON CONFLICT DO NOTHING;

INSERT INTO public.menu_categories (id, tenant_id, branch_id, name_en, name_ar, sort_order, is_active)
VALUES
    ('11111111-1111-1111-1111-111111111104', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111103', 'Category A', 'Category A Arabic', 0, true),
    ('22222222-2222-2222-2222-222222222204', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222203', 'Category B', 'Category B Arabic', 0, true)
ON CONFLICT DO NOTHING;

INSERT INTO public.menu_items (
    id, tenant_id, category_id, name_en, name_ar, description_en, description_ar,
    price, currency, is_available
)
VALUES
    ('11111111-1111-1111-1111-111111111105', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111104', 'Item A', 'Item A Arabic', 'Test item A', 'Test item A Arabic', 12.50, 'AED', true),
    ('22222222-2222-2222-2222-222222222205', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222204', 'Item B', 'Item B Arabic', 'Test item B', 'Test item B Arabic', 15.00, 'AED', true)
ON CONFLICT DO NOTHING;

INSERT INTO public.orders (
    id, tenant_id, branch_id, customer_user_id, status, idempotency_key, total_amount, currency
)
VALUES
    ('11111111-1111-1111-1111-111111111106', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111103', '11111111-1111-1111-1111-111111111101', 'pending', 'rls-order-a', 12.50, 'AED'),
    ('22222222-2222-2222-2222-222222222206', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222203', '22222222-2222-2222-2222-222222222201', 'pending', 'rls-order-b', 15.00, 'AED')
ON CONFLICT DO NOTHING;

INSERT INTO public.order_items (
    id, tenant_id, order_id, menu_item_id, quantity, unit_price, line_total, currency
)
VALUES
    ('11111111-1111-1111-1111-111111111107', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111106', '11111111-1111-1111-1111-111111111105', 1, 12.50, 12.50, 'AED'),
    ('22222222-2222-2222-2222-222222222207', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222206', '22222222-2222-2222-2222-222222222205', 1, 15.00, 15.00, 'AED')
ON CONFLICT DO NOTHING;

INSERT INTO public.payments (
    id, tenant_id, order_id, provider, provider_reference, status, amount, currency
)
VALUES
    ('11111111-1111-1111-1111-111111111108', '11111111-1111-1111-1111-111111111111', '11111111-1111-1111-1111-111111111106', 'test', 'rls-payment-a', 'pending', 12.50, 'AED'),
    ('22222222-2222-2222-2222-222222222208', '22222222-2222-2222-2222-222222222222', '22222222-2222-2222-2222-222222222206', 'test', 'rls-payment-b', 'pending', 15.00, 'AED')
ON CONFLICT DO NOTHING;

COMMIT;

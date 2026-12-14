-- Run with psql as app_user in a fresh connection after rls_setup.sql.
\set ON_ERROR_STOP on

BEGIN;

-- Without app.current_tenant, each populated tenant table must return zero rows or reject the query.
\echo 'Checking behavior with no tenant context'
DO $$
DECLARE
    table_name text;
    visible_rows bigint;
BEGIN
    FOREACH table_name IN ARRAY ARRAY[
        'tenants', 'users', 'roles', 'user_roles', 'branches',
        'menu_categories', 'menu_items', 'orders', 'order_items', 'payments'
    ] LOOP
        RAISE NOTICE 'Checking no-tenant query: public.%', table_name;
        BEGIN
            EXECUTE format('SELECT count(*) FROM public.%I', table_name)
                INTO visible_rows;
            IF visible_rows <> 0 THEN
                RAISE EXCEPTION 'No-tenant query exposed % row(s) from public.%', visible_rows, table_name;
            END IF;
            RAISE NOTICE 'PASS: public.% returned zero rows', table_name;
        EXCEPTION
            WHEN undefined_object OR invalid_text_representation THEN
                RAISE NOTICE 'PASS: public.% rejected query without tenant context (%: %)',
                    table_name, SQLSTATE, SQLERRM;
        END;
    END LOOP;
END
$$;

-- Set Tenant A and verify exactly its fixture row is visible in every tenant table.
\echo 'Setting Tenant A context'
SELECT set_config('app.current_tenant', '11111111-1111-1111-1111-111111111111', false);

DO $$
DECLARE
    table_name text;
    visible_rows bigint;
    matching_rows bigint;
    other_rows bigint;
    expected_tenant_id uuid := '11111111-1111-1111-1111-111111111111';
BEGIN
    FOREACH table_name IN ARRAY ARRAY[
        'tenants', 'users', 'roles', 'user_roles', 'branches',
        'menu_categories', 'menu_items', 'orders', 'order_items', 'payments'
    ] LOOP
        RAISE NOTICE 'Checking Tenant A visibility: public.%', table_name;
        EXECUTE format(
            'SELECT count(*), count(*) FILTER (WHERE tenant_id = $1), count(*) FILTER (WHERE tenant_id <> $1) FROM public.%I',
            table_name
        )
        INTO visible_rows, matching_rows, other_rows
        USING expected_tenant_id;

        IF visible_rows <> 1 OR matching_rows <> 1 OR other_rows <> 0 THEN
            RAISE EXCEPTION
                'Tenant A visibility failed for public.%: visible %, matching %, other %',
                table_name, visible_rows, matching_rows, other_rows;
        END IF;
        RAISE NOTICE 'PASS: public.% exposed only Tenant A row', table_name;
    END LOOP;
END
$$;

-- Switch to Tenant B and verify exactly its fixture row is visible in every tenant table.
\echo 'Setting Tenant B context'
SELECT set_config('app.current_tenant', '22222222-2222-2222-2222-222222222222', false);

DO $$
DECLARE
    table_name text;
    visible_rows bigint;
    matching_rows bigint;
    other_rows bigint;
    expected_tenant_id uuid := '22222222-2222-2222-2222-222222222222';
BEGIN
    FOREACH table_name IN ARRAY ARRAY[
        'tenants', 'users', 'roles', 'user_roles', 'branches',
        'menu_categories', 'menu_items', 'orders', 'order_items', 'payments'
    ] LOOP
        RAISE NOTICE 'Checking Tenant B visibility: public.%', table_name;
        EXECUTE format(
            'SELECT count(*), count(*) FILTER (WHERE tenant_id = $1), count(*) FILTER (WHERE tenant_id <> $1) FROM public.%I',
            table_name
        )
        INTO visible_rows, matching_rows, other_rows
        USING expected_tenant_id;

        IF visible_rows <> 1 OR matching_rows <> 1 OR other_rows <> 0 THEN
            RAISE EXCEPTION
                'Tenant B visibility failed for public.%: visible %, matching %, other %',
                table_name, visible_rows, matching_rows, other_rows;
        END IF;
        RAISE NOTICE 'PASS: public.% exposed only Tenant B row', table_name;
    END LOOP;
END
$$;

-- Return to Tenant A; the insert uses valid Tenant B references and must fail only at the RLS check.
\echo 'Checking cross-tenant insert rejection while Tenant A is active'
SELECT set_config('app.current_tenant', '11111111-1111-1111-1111-111111111111', false);
DO $$
DECLARE
    rejected boolean := false;
BEGIN
    BEGIN
        INSERT INTO public.menu_categories (
            id, tenant_id, branch_id, name_en, name_ar, sort_order, is_active
        )
        VALUES (
            '33333333-3333-3333-3333-333333333301',
            '22222222-2222-2222-2222-222222222222',
            '22222222-2222-2222-2222-222222222203',
            'Cross-tenant category', 'Cross-tenant category Arabic', 0, true
        );
    EXCEPTION
        WHEN insufficient_privilege THEN
            rejected := true;
    END;

    IF NOT rejected THEN
        RAISE EXCEPTION 'RLS allowed an insert for Tenant B while Tenant A was active';
    END IF;
    RAISE NOTICE 'PASS: cross-tenant insert was rejected';
END
$$;

-- Updating Tenant B's menu item while Tenant A is active must affect zero rows.
\echo 'Checking cross-tenant update affects zero rows'
DO $$
DECLARE
    affected_rows bigint;
BEGIN
    UPDATE public.menu_items
    SET name_en = 'Unexpected update'
    WHERE tenant_id = '22222222-2222-2222-2222-222222222222'
      AND id = '22222222-2222-2222-2222-222222222205';
    GET DIAGNOSTICS affected_rows = ROW_COUNT;

    IF affected_rows <> 0 THEN
        RAISE EXCEPTION 'Cross-tenant update affected % row(s)', affected_rows;
    END IF;
    RAISE NOTICE 'PASS: cross-tenant update affected zero rows';
END
$$;

-- Deleting Tenant B's payment while Tenant A is active must affect zero rows.
\echo 'Checking cross-tenant delete affects zero rows'
DO $$
DECLARE
    affected_rows bigint;
BEGIN
    DELETE FROM public.payments
    WHERE tenant_id = '22222222-2222-2222-2222-222222222222'
      AND id = '22222222-2222-2222-2222-222222222208';
    GET DIAGNOSTICS affected_rows = ROW_COUNT;

    IF affected_rows <> 0 THEN
        RAISE EXCEPTION 'Cross-tenant delete affected % row(s)', affected_rows;
    END IF;
    RAISE NOTICE 'PASS: cross-tenant delete affected zero rows';
END
$$;

-- Keep the verification read-only even if the script is later extended.
ROLLBACK;

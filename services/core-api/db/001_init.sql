-- PostgreSQL 16 provides gen_random_uuid() natively, so no extension is needed.
-- Tenant IDs are the tenant table's primary keys; every other row carries the same scope.
CREATE TABLE public.tenants (
    tenant_id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL,
    slug text NOT NULL UNIQUE,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);

-- Tenant-scoped uniqueness and composite keys prevent relationships across tenants.
CREATE TABLE public.users (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    email text NOT NULL,
    display_name text NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT users_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT users_tenant_email_key UNIQUE (tenant_id, email)
);

CREATE TABLE public.roles (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    name text NOT NULL,
    description text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT roles_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT roles_tenant_name_key UNIQUE (tenant_id, name)
);

-- The join table has its own UUID key while its composite FKs enforce tenant consistency.
CREATE TABLE public.user_roles (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    user_id uuid NOT NULL,
    role_id uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT user_roles_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT user_roles_tenant_user_role_key UNIQUE (tenant_id, user_id, role_id),
    CONSTRAINT user_roles_tenant_user_fk
        FOREIGN KEY (tenant_id, user_id)
        REFERENCES public.users (tenant_id, id),
    CONSTRAINT user_roles_tenant_role_fk
        FOREIGN KEY (tenant_id, role_id)
        REFERENCES public.roles (tenant_id, id)
);

CREATE TABLE public.branches (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    name text NOT NULL,
    address text,
    timezone text NOT NULL DEFAULT 'Asia/Dubai',
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT branches_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT branches_tenant_name_key UNIQUE (tenant_id, name)
);

-- Categories are branch-specific; localized names are stored side by side for bilingual menus.
CREATE TABLE public.menu_categories (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    branch_id uuid NOT NULL,
    name_en text NOT NULL,
    name_ar text NOT NULL,
    sort_order integer NOT NULL DEFAULT 0,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT menu_categories_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT menu_categories_tenant_branch_fk
        FOREIGN KEY (tenant_id, branch_id)
        REFERENCES public.branches (tenant_id, id)
);

-- Item price and currency are captured with the item; order lines separately snapshot prices.
CREATE TABLE public.menu_items (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    category_id uuid NOT NULL,
    name_en text NOT NULL,
    name_ar text NOT NULL,
    description_en text,
    description_ar text,
    price numeric(12, 2) NOT NULL CHECK (price >= 0),
    currency char(3) NOT NULL DEFAULT 'AED',
    is_available boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT menu_items_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT menu_items_tenant_category_fk
        FOREIGN KEY (tenant_id, category_id)
        REFERENCES public.menu_categories (tenant_id, id)
);

-- Idempotency keys are unique within a tenant; status is constrained to the order lifecycle.
CREATE TYPE public.order_status AS ENUM (
    'pending',
    'confirmed',
    'preparing',
    'ready',
    'completed',
    'cancelled'
);

CREATE TABLE public.orders (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    branch_id uuid NOT NULL,
    customer_user_id uuid,
    status public.order_status NOT NULL DEFAULT 'pending',
    idempotency_key text NOT NULL,
    total_amount numeric(12, 2) NOT NULL DEFAULT 0 CHECK (total_amount >= 0),
    currency char(3) NOT NULL DEFAULT 'AED',
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT orders_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT orders_tenant_idempotency_key UNIQUE (tenant_id, idempotency_key),
    CONSTRAINT orders_tenant_branch_fk
        FOREIGN KEY (tenant_id, branch_id)
        REFERENCES public.branches (tenant_id, id),
    CONSTRAINT orders_tenant_customer_fk
        FOREIGN KEY (tenant_id, customer_user_id)
        REFERENCES public.users (tenant_id, id)
);

-- Quantity and monetary snapshots preserve the purchased item details if the menu later changes.
CREATE TABLE public.order_items (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    order_id uuid NOT NULL,
    menu_item_id uuid NOT NULL,
    quantity integer NOT NULL CHECK (quantity > 0),
    unit_price numeric(12, 2) NOT NULL CHECK (unit_price >= 0),
    line_total numeric(12, 2) NOT NULL CHECK (line_total >= 0),
    currency char(3) NOT NULL DEFAULT 'AED',
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT order_items_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT order_items_tenant_order_fk
        FOREIGN KEY (tenant_id, order_id)
        REFERENCES public.orders (tenant_id, id),
    CONSTRAINT order_items_tenant_menu_item_fk
        FOREIGN KEY (tenant_id, menu_item_id)
        REFERENCES public.menu_items (tenant_id, id)
);

-- Payments are separate records so an order can have multiple attempts or partial payments.
CREATE TABLE public.payments (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    order_id uuid NOT NULL,
    provider text NOT NULL,
    provider_reference text,
    status text NOT NULL DEFAULT 'pending'
        CHECK (status IN ('pending', 'authorized', 'captured', 'failed', 'refunded', 'cancelled')),
    amount numeric(12, 2) NOT NULL CHECK (amount >= 0),
    currency char(3) NOT NULL DEFAULT 'AED',
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT payments_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT payments_tenant_order_fk
        FOREIGN KEY (tenant_id, order_id)
        REFERENCES public.orders (tenant_id, id)
);

-- Composite indexes lead with tenant_id for tenant-scoped lookups and FK checks.
CREATE INDEX user_roles_tenant_role_idx ON public.user_roles (tenant_id, role_id);
CREATE INDEX menu_categories_tenant_branch_idx ON public.menu_categories (tenant_id, branch_id);
CREATE INDEX menu_items_tenant_category_idx ON public.menu_items (tenant_id, category_id);
CREATE INDEX orders_tenant_branch_created_idx ON public.orders (tenant_id, branch_id, created_at DESC);
CREATE INDEX orders_tenant_customer_created_idx ON public.orders (tenant_id, customer_user_id, created_at DESC);
CREATE INDEX orders_tenant_status_created_idx ON public.orders (tenant_id, status, created_at DESC);
CREATE INDEX order_items_tenant_order_idx ON public.order_items (tenant_id, order_id);
CREATE INDEX order_items_tenant_menu_item_idx ON public.order_items (tenant_id, menu_item_id);
CREATE INDEX payments_tenant_order_idx ON public.payments (tenant_id, order_id);
CREATE UNIQUE INDEX payments_tenant_provider_reference_key
    ON public.payments (tenant_id, provider, provider_reference)
    WHERE provider_reference IS NOT NULL;

-- Keep updated_at current without relying on each application writer to remember it.
CREATE FUNCTION public.set_updated_at()
RETURNS trigger
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
BEGIN
    NEW.updated_at = pg_catalog.now();
    RETURN NEW;
END;
$$;

CREATE TRIGGER tenants_set_updated_at BEFORE UPDATE ON public.tenants
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER users_set_updated_at BEFORE UPDATE ON public.users
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER roles_set_updated_at BEFORE UPDATE ON public.roles
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER user_roles_set_updated_at BEFORE UPDATE ON public.user_roles
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER branches_set_updated_at BEFORE UPDATE ON public.branches
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER menu_categories_set_updated_at BEFORE UPDATE ON public.menu_categories
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER menu_items_set_updated_at BEFORE UPDATE ON public.menu_items
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER orders_set_updated_at BEFORE UPDATE ON public.orders
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER order_items_set_updated_at BEFORE UPDATE ON public.order_items
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
CREATE TRIGGER payments_set_updated_at BEFORE UPDATE ON public.payments
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();

-- FORCE keeps the policy active for table owners as well as ordinary application roles.
-- Set app.current_tenant for each transaction; tenant provisioning must supply its tenant UUID.
ALTER TABLE public.tenants ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.tenants FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.tenants
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.users ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.users FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.users
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.roles ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.roles FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.roles
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.user_roles ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.user_roles FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.user_roles
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.branches ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.branches FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.branches
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.menu_categories ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.menu_categories FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.menu_categories
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.menu_items ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.menu_items FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.menu_items
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.orders ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.orders FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.orders
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.order_items ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.order_items FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.order_items
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

ALTER TABLE public.payments ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.payments FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON public.payments
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

-- Upgrade older tenant tables that predate tenant slugs.
ALTER TABLE public.tenants ADD COLUMN IF NOT EXISTS slug text;
UPDATE public.tenants
SET slug = tenant_id::text
WHERE slug IS NULL;
ALTER TABLE public.tenants ALTER COLUMN slug SET NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS tenants_slug_key ON public.tenants (slug);

ALTER TABLE public.users ADD COLUMN IF NOT EXISTS password_hash text;

CREATE TABLE IF NOT EXISTS public.refresh_tokens (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id uuid NOT NULL REFERENCES public.tenants (tenant_id),
    user_id uuid NOT NULL,
    token_hash text NOT NULL UNIQUE,
    expires_at timestamptz NOT NULL,
    revoked_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT refresh_tokens_tenant_id_id_key UNIQUE (tenant_id, id),
    CONSTRAINT refresh_tokens_tenant_user_fk
        FOREIGN KEY (tenant_id, user_id)
        REFERENCES public.users (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS refresh_tokens_tenant_user_idx
    ON public.refresh_tokens (tenant_id, user_id);

GRANT USAGE ON SCHEMA public TO app_user;

ALTER TABLE public.refresh_tokens ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.refresh_tokens FORCE ROW LEVEL SECURITY;
DROP TRIGGER IF EXISTS refresh_tokens_set_updated_at ON public.refresh_tokens;
CREATE TRIGGER refresh_tokens_set_updated_at BEFORE UPDATE ON public.refresh_tokens
    FOR EACH ROW EXECUTE FUNCTION public.set_updated_at();
DROP POLICY IF EXISTS tenant_isolation ON public.refresh_tokens;
CREATE POLICY tenant_isolation ON public.refresh_tokens
    USING (tenant_id = current_setting('app.current_tenant')::uuid)
    WITH CHECK (tenant_id = current_setting('app.current_tenant')::uuid);

CREATE OR REPLACE FUNCTION public.resolve_tenant(p_slug text)
RETURNS uuid
LANGUAGE sql
STABLE
SECURITY DEFINER
SET search_path = public
AS $$
    SELECT t.tenant_id
    FROM public.tenants AS t
    WHERE t.slug = p_slug
$$;

REVOKE ALL ON FUNCTION public.resolve_tenant(text) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.resolve_tenant(text) TO app_user;

GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO app_user;
GRANT USAGE ON TYPE public.order_status TO app_user;
GRANT EXECUTE ON FUNCTION public.set_updated_at() TO app_user;

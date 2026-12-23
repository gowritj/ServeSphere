ALTER TABLE public.orders
    ADD COLUMN request_hash text,
    ADD COLUMN notes text;

ALTER TABLE public.order_items
    ADD COLUMN name_en text,
    ADD COLUMN name_ar text;

UPDATE public.order_items AS order_item
SET name_en = menu_item.name_en,
    name_ar = menu_item.name_ar
FROM public.menu_items AS menu_item
WHERE menu_item.tenant_id = order_item.tenant_id
  AND menu_item.id = order_item.menu_item_id;

ALTER TABLE public.order_items
    ALTER COLUMN name_en SET NOT NULL,
    ALTER COLUMN name_ar SET NOT NULL;

GRANT SELECT, INSERT, UPDATE, DELETE ON public.orders, public.order_items TO app_user;

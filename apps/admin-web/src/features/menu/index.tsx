import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { Plus } from "lucide-react";
import { categories, items, size, type Entry, type Kind } from "./data";
import { Editor, type Action } from "./Editor";
export function Menu({ tenant, user }: { tenant: string; user: string }) {
  const { t, i18n } = useTranslation();
  const client = useQueryClient();
  const [kind, setKind] = useState<Kind>("items");
  const [page, setPage] = useState(1);
  const [filter, setFilter] = useState("");
  const [action, setAction] = useState<Action>();
  const item = kind === "items";
  const scope = [tenant, "menu", user];
  const list = useQuery({
    queryKey: [...scope, "items", filter, page],
    queryFn: () => items(page, filter),
    enabled: item,
  });
  const options = useQuery({
    queryKey: [...scope, "categories"],
    queryFn: categories,
  });
  const all = options.data ?? [];
  const rows: Entry[] = item
    ? (list.data?.items ?? [])
    : all.slice((page - 1) * size, page * size);
  const total = item ? (list.data?.totalCount ?? 0) : all.length;
  const pages = Math.max(1, Math.ceil(total / size));
  const failed = options.isError || (item && list.isError);
  const loading = options.isPending || (item && list.isPending);
  const money = new Intl.NumberFormat(i18n.language, {
    style: "currency",
    currency: "AED",
  });
  async function done() {
    if (action?.remove && page > 1 && rows.length === 1) setPage(page - 1);
    if (item && action?.remove === false) setPage(1);
    await client.invalidateQueries({ queryKey: [tenant, "menu"] });
    setAction(undefined);
  }
  return (
    <section>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-4">
        <div className="flex rounded-xl bg-stone-200/70 p-1">
          {(["items", "categories"] as const).map((key) => (
            <button
              key={key}
              aria-pressed={key === kind}
              onClick={() => {
                setKind(key);
                setPage(1);
                setFilter("");
              }}
              className="rounded-lg px-4 py-2 text-sm font-medium aria-pressed:bg-white aria-pressed:shadow-sm"
            >
              {t(key)}
            </button>
          ))}
        </div>
        {item && (
          <select
            aria-label={t("filter")}
            value={filter}
            onChange={(e) => {
              setFilter(e.target.value);
              setPage(1);
            }}
            className="max-w-full rounded-lg border border-stone-300 bg-white px-3 py-2 text-sm"
          >
            <option value="">{t("allCategories")}</option>
            {all.map((c) => (
              <option key={c.id} value={c.id}>
                {i18n.language === "ar" ? c.nameAr : c.nameEn}
              </option>
            ))}
          </select>
        )}
        <button
          className="inline-flex items-center gap-2 rounded-lg bg-teal-800 px-4 py-2 text-white disabled:opacity-50"
          disabled={item && !all.length}
          onClick={() =>
            setAction({
              entry: item ? { categoryId: filter } : {},
              remove: false,
            })
          }
        >
          <Plus size={17} />
          {t(item ? "addItem" : "addCategory")}
        </button>
      </div>
      {failed ? (
        <div role="alert">
          {t("error")}{" "}
          <button
            className="underline"
            onClick={() => {
              void options.refetch();
              if (item) void list.refetch();
            }}
          >
            {t("retry")}
          </button>
        </div>
      ) : loading ? (
        <p role="status">{t("loading")}</p>
      ) : (
        <>
          {!rows.length ? (
            <div className="rounded-xl border border-dashed border-stone-300 p-10 text-center">
              <p role="status">{t("empty")}</p>
              {item && !all.length && (
                <button
                  className="mt-3 text-teal-800 underline"
                  onClick={() => {
                    setKind("categories");
                    setPage(1);
                  }}
                >
                  {t("firstCategory")}
                </button>
              )}
            </div>
          ) : (
            <ul className="divide-y divide-stone-200 rounded-xl border border-stone-200 bg-white">
              {rows.map((row) => (
                <li
                  key={row.id}
                  className="flex flex-wrap items-center gap-4 p-4"
                >
                  <div className="min-w-0 flex-1 wrap-anywhere">
                    <p className="font-semibold">
                      <bdi>
                        {i18n.language === "ar" ? row.nameAr : row.nameEn}
                      </bdi>
                    </p>
                    <p className="text-sm text-stone-500">
                      <bdi>
                        {i18n.language === "ar" ? row.nameEn : row.nameAr}
                      </bdi>
                    </p>
                  </div>
                  {item && (
                    <span className="font-medium tabular-nums">
                      {money.format(row.price ?? 0)}
                    </span>
                  )}
                  <span className="text-sm text-stone-600">
                    {t(
                      (item ? row.isAvailable : row.isActive)
                        ? item
                          ? "isAvailable"
                          : "isActive"
                        : "inactive",
                    )}
                  </span>
                  <div className="flex gap-4 text-sm font-medium">
                    <button
                      className="text-teal-800"
                      onClick={() => setAction({ entry: row, remove: false })}
                    >
                      {t("edit")}
                    </button>
                    <button
                      className="text-red-700"
                      onClick={() => setAction({ entry: row, remove: true })}
                    >
                      {t("delete")}
                    </button>
                  </div>
                </li>
              ))}
            </ul>
          )}
          {(pages > 1 || page > 1) && (
            <div className="mt-5 flex items-center justify-end gap-5 text-sm">
              <button
                disabled={page === 1}
                className="disabled:opacity-40"
                onClick={() => setPage(page - 1)}
              >
                {t("previous")}
              </button>
              <span>
                {page} / {pages}
              </span>
              <button
                className="disabled:opacity-40"
                disabled={page >= pages}
                onClick={() => setPage(page + 1)}
              >
                {t("next")}
              </button>
            </div>
          )}
        </>
      )}
      {action && (
        <Editor
          {...action}
          tenant={tenant}
          kind={kind}
          options={all}
          close={() => setAction(undefined)}
          done={done}
        />
      )}
    </section>
  );
}

import {
  useEffect,
  useMemo,
  useRef,
  useState,
  useSyncExternalStore,
} from "react";
import { useQuery, useQueryClient, useMutation } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { subscribe, snapshot } from "../auth/session";
import {
  action,
  advance,
  loadOrders,
  next,
  stages,
  transition,
  type Order,
  type Stage,
} from "./data";
import { connectOrders, type ConnectionState, type Update } from "./live";

function Card({
  order,
  stage,
  fresh,
  notify,
  apply,
}: {
  order: Order;
  stage: Stage;
  fresh: boolean;
  notify: (key: string) => void;
  apply: (event: Update) => void;
}) {
  const { t, i18n } = useTranslation();
  const change = useMutation({
    mutationFn: () => advance(order.id!, stage),
    onSuccess: () => apply({ orderId: order.id!, status: next[stage] }),
    onError: (error) =>
      notify(error.message === "conflict" ? "conflict" : "advanceError"),
  });
  const lang = i18n.language;
  return (
    <article
      className={
        "rounded-xl bg-white p-3 shadow-sm " +
        (fresh ? "ring-2 ring-amber-400" : "border border-stone-200")
      }
    >
      <header className="flex flex-wrap items-center justify-between gap-1">
        <bdi dir="ltr" title={order.id} className="font-mono text-sm font-bold">
          #{order.id?.slice(0, 8)}
        </bdi>
        {order.createdAt && (
          <time className="text-xs text-stone-600" dateTime={order.createdAt}>
            {new Date(order.createdAt).toLocaleTimeString(lang, {
              hour: "2-digit",
              minute: "2-digit",
              timeZone: "Asia/Dubai",
            })}
          </time>
        )}
      </header>
      {fresh && (
        <span className="text-xs font-bold text-amber-800">{t("fresh")}</span>
      )}
      <ul className="my-3 space-y-2 border-y border-stone-100 py-3 text-sm">
        {order.items?.map((line, index) => (
          <li key={line.id ?? index} className="flex gap-2">
            <span className="font-medium text-teal-800">{line.quantity}×</span>
            <bdi className="wrap-anywhere">
              {lang === "ar" ? line.nameAr : line.nameEn}
            </bdi>
          </li>
        ))}
      </ul>
      <p className="mb-3 font-semibold tabular-nums">
        {new Intl.NumberFormat(lang, {
          style: "currency",
          currency: "AED",
          currencyDisplay: "code",
        }).format(order.totalAmount ?? 0)}
      </p>
      <button
        className="w-full rounded-lg bg-teal-800 px-2 py-2 text-sm font-semibold text-white hover:bg-teal-900 disabled:opacity-50"
        disabled={change.isPending}
        onClick={() => change.mutate()}
      >
        {t(change.isPending ? "loading" : action[stage])}
      </button>
    </article>
  );
}

export function Orders({ tenant, user }: { tenant: string; user: string }) {
  const { t } = useTranslation();
  const session = useSyncExternalStore(subscribe, snapshot);
  const client = useQueryClient();
  const queryKey = useMemo(() => [tenant, user, "orders"], [tenant, user]);
  const query = useQuery({
    queryKey,
    queryFn: ({ signal }) => loadOrders(signal),
  });
  const [state, setState] = useState<ConnectionState>("connecting");
  const [highlight, setHighlight] = useState(true);
  const [fresh, setFresh] = useState<string[]>([]);
  const [toast, setToast] = useState<{ key: string }>();
  const previous = useRef<Set<string | undefined> | null>(null);
  const ready = !!query.data;
  const { sync, apply } = useMemo(() => {
    const sync = () => {
      void client.invalidateQueries({ queryKey });
    };
    function apply(event: Update) {
      const rows = client.getQueryData<Order[]>(queryKey);
      if (!rows?.some((o) => o.id === event.orderId)) {
        sync();
        return;
      }
      client.setQueryData(queryKey, transition(rows, event));
      if (client.isFetching({ queryKey })) sync();
    }
    return { sync, apply };
  }, [client, queryKey]);
  useEffect(() => {
    if (!ready || !session) return;
    return connectOrders(setState, apply, sync);
  }, [ready, session, apply, sync]);
  useEffect(() => {
    if (!query.data) return;
    const before = previous.current;
    previous.current = new Set(query.data.map((o) => o.id));
    if (!before || !highlight) return;
    const added = query.data.flatMap((o) =>
      o.id && o.status === "pending" && !before.has(o.id) ? [o.id] : [],
    );
    if (added.length) setFresh((old) => [...old, ...added]);
  }, [query.data, highlight]);
  useEffect(() => {
    if (!fresh.length) return;
    const timer = setTimeout(() => setFresh([]), 10000);
    return () => clearTimeout(timer);
  }, [fresh]);
  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(undefined), 5000);
    return () => clearTimeout(timer);
  }, [toast]);
  function notify(key: string) {
    setToast({ key });
    sync();
  }
  if (query.isPending) return <p role="status">{t("loading")}</p>;
  return (
    <section>
      <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <h1 className="text-2xl font-semibold">{t("orders")}</h1>
          {ready && (
            <span
              role="status"
              className={
                "rounded-full px-3 py-1 text-xs font-semibold " +
                (state === "live"
                  ? "bg-teal-100 text-teal-900"
                  : "bg-amber-100 text-amber-900")
              }
            >
              {t(state)}
            </span>
          )}
        </div>
        <label className="text-sm">
          <input
            type="checkbox"
            className="me-2 accent-teal-800"
            checked={highlight}
            onChange={(e) => {
              setHighlight(e.target.checked);
              setFresh([]);
            }}
          />
          {t("highlights")}
        </label>
      </div>
      {query.isError && (
        <p role="alert">
          {t("error")}{" "}
          <button className="underline" onClick={() => void query.refetch()}>
            {t("retry")}
          </button>
        </p>
      )}
      {!query.isError && !query.data?.length && (
        <p className="mb-4 text-stone-600">{t("empty")}</p>
      )}
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {stages.map((stage, index) => {
          const cards =
            query.data?.filter((order) => order.status === stage) ?? [];
          return (
            <section
              key={stage}
              aria-label={t(stage)}
              className="min-w-0 rounded-2xl bg-stone-100 p-3"
            >
              <h2 className="mb-4 flex items-center gap-2 font-semibold">
                <span
                  className={
                    "size-2 rounded-full " +
                    [
                      "bg-amber-500",
                      "bg-sky-600",
                      "bg-violet-600",
                      "bg-teal-600",
                    ][index]
                  }
                />
                {t(stage)}
                <span className="ms-auto rounded-full bg-white px-2 text-sm">
                  {cards.length}
                </span>
              </h2>
              <div className="space-y-3">
                {cards.map((order) => (
                  <Card
                    key={order.id}
                    order={order}
                    stage={stage}
                    fresh={stage === "pending" && fresh.includes(order.id!)}
                    notify={notify}
                    apply={apply}
                  />
                ))}
              </div>
            </section>
          );
        })}
      </div>
      {toast && (
        <p
          role="alert"
          className="fixed end-5 bottom-5 z-10 max-w-sm rounded-xl bg-stone-900 p-4 text-white shadow-lg"
        >
          {t(toast.key)}
        </p>
      )}
    </section>
  );
}

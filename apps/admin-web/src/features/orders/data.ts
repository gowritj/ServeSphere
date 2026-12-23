import { api } from "../../api/client";
import type { components } from "../../api/schema";
import type { Update } from "./live";
export type Order = components["schemas"]["OrderResponse"];
export const stages = ["pending", "confirmed", "preparing", "ready"] as const;
export type Stage = (typeof stages)[number];
export const next = {
  pending: "confirmed",
  confirmed: "preparing",
  preparing: "ready",
  ready: "completed",
} as const;
export const action = {
  pending: "confirmOrder",
  confirmed: "prepareOrder",
  preparing: "readyOrder",
  ready: "completeOrder",
} as const;
const active = (status?: string | null) => stages.some((s) => s === status);
export async function loadOrders(signal: AbortSignal) {
  async function page(number: number, status?: Stage) {
    const { data } = await api.GET("/orders", {
      signal,
      params: { query: { page: number, pageSize: 100, status } },
    });
    if (!data) throw new Error("Orders unavailable");
    return data;
  }
  const first = await page(1);
  if ((first.totalCount ?? 0) <= 100)
    return (first.items ?? []).filter((o) => active(o.status));
  // For larger tenants, avoid downloading the entire completed order history.
  const batches = await Promise.all(
    stages.map(async (status) => {
      const rows: Order[] = [];
      for (let n = 1; ; n++) {
        const data = await page(n, status);
        rows.push(...(data.items ?? []));
        if (!data.items?.length || rows.length >= (data.totalCount ?? 0))
          return rows;
      }
    }),
  );
  return Array.from(
    new Map(batches.flat().map((order) => [order.id, order])).values(),
  );
}
export function transition(rows: Order[], { orderId, status }: Update) {
  if (!active(status)) return rows.filter((o) => o.id !== orderId);
  return rows.map((order) => {
    if (
      order.id !== orderId ||
      stages.indexOf(order.status as Stage) >= stages.indexOf(status as Stage)
    )
      return order;
    return { ...order, status };
  });
}
export async function advance(id: string, stage: Stage) {
  const { response } = await api.PATCH("/orders/{id}/status", {
    params: { path: { id } },
    body: { status: next[stage] },
  });
  if (!response.ok)
    throw new Error(response.status === 409 ? "conflict" : "advanceError");
}

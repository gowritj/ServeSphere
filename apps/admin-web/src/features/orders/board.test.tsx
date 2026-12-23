import { it, expect, vi, beforeEach, afterEach } from "vitest";
import {
  render,
  screen,
  within,
  act,
  fireEvent,
  cleanup,
  waitFor,
} from "@testing-library/react";
import "@testing-library/jest-dom/vitest";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import i18n from "../../i18n";
import { login, logout } from "../auth/session";
import { Orders } from "./index";
import type { Update } from "./live";
import { api } from "../../api/client";

const hub = vi.hoisted(() => {
  for (const key of ["localStorage", "sessionStorage"]) {
    const map = new Map<string, string>();
    vi.stubGlobal(key, {
      getItem: (k: string) => map.get(k) ?? null,
      setItem: (k: string, v: string) => map.set(k, v),
      removeItem: (k: string) => map.delete(k),
    });
  }
  return {
    start: vi.fn(async () => {}),
    stop: vi.fn(async () => {}),
    on: vi.fn(),
    off: vi.fn(),
    onclose: vi.fn(),
    onreconnecting: vi.fn(),
    onreconnected: vi.fn(),
    url: vi.fn(),
  };
});
vi.mock("@microsoft/signalr", () => ({
  LogLevel: { Warning: 3 },
  HubConnectionBuilder: class {
    withUrl(...args: unknown[]) {
      hub.url(...args);
      return this;
    }
    withAutomaticReconnect() {
      return this;
    }
    configureLogging() {
      return this;
    }
    build() {
      return hub;
    }
  },
}));
const first = {
  id: "abc12345-1234",
  status: "pending",
  createdAt: "2026-01-01T09:00:00Z",
  totalAmount: 12.5,
  items: [{ quantity: 2, nameEn: "Tea", nameAr: "شاي" }],
};
let rows = [first];
const send = vi.fn<(r: Request) => Promise<Response>>();
const session = (v: number) => ({
  accessToken:
    "a." +
    btoa(JSON.stringify({ tenant_id: "t", sub: "u", role: ["Staff"], v })) +
    ".x",
  refreshToken: "r" + v,
});
let client: QueryClient;
beforeEach(async () => {
  vi.clearAllMocks();
  rows = [first];
  send.mockReset().mockImplementation(async (r) => {
    if (r.url.endsWith("/auth/login")) return Response.json(session(1));
    if (r.url.endsWith("/auth/refresh")) return Response.json(session(2));
    return Response.json({ items: rows, totalCount: rows.length });
  });
  vi.stubGlobal("fetch", send);
  await login({
    tenantSlug: "cafe",
    email: "test@example.invalid",
    password: "test",
  });
  client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <Orders tenant="t" user="u" />
    </QueryClientProvider>,
  );
  await screen.findByText("Live");
  await waitFor(() => expect(client.isFetching()).toBe(0));
});
afterEach(async () => {
  cleanup();
  client.clear();
  await logout();
  await i18n.changeLanguage("en");
});
function emit(value: Update) {
  expect(hub.on.mock.calls[0][0]).toBe("OrderUpdated");
  act(() => hub.on.mock.calls[0][1](value));
}
it("moves a cached card, translates names and removes completed orders", async () => {
  expect(screen.getByText(/AED/)).toHaveTextContent(/12.50/);
  expect(screen.getByText("#abc12345")).toBeVisible();
  const calls = send.mock.calls.length;
  emit({ orderId: first.id, status: "confirmed" });
  expect(
    await within(screen.getByRole("region", { name: "Confirmed" })).findByText(
      "Tea",
    ),
  ).toBeVisible();
  expect(send).toHaveBeenCalledTimes(calls);
  await act(async () => {
    await i18n.changeLanguage("ar");
  });
  expect(screen.getByText("شاي")).toBeVisible();
  emit({ orderId: first.id, status: "completed" });
  await waitFor(() => expect(screen.queryByText("شاي")).toBeNull());
});
it("fetches unknown orders and lets the operator disable highlights", async () => {
  rows.push({ ...first, id: "second" });
  emit({ orderId: "second", status: "pending" });
  expect(await screen.findByText("New")).toBeVisible();
  fireEvent.click(screen.getByRole("checkbox"));
  expect(screen.queryByText("New")).toBeNull();
  rows.push({ ...first, id: "third" });
  emit({ orderId: "third", status: "pending" });
  await screen.findByText("#third");
  expect(screen.queryByText("New")).toBeNull();
});
it("advances through the next valid status", async () => {
  fireEvent.click(screen.getByText("Confirm"));
  await screen.findByText("Start preparing");
  const patch = send.mock.calls.find(([r]) => r.method === "PATCH")![0];
  expect(patch.url).toContain("/orders/" + first.id + "/status");
  expect(await patch.json()).toEqual({ status: "confirmed" });
});
it("shows a conflict toast and reloads the server state on 409", async () => {
  rows = [{ ...first, status: "ready" }];
  send.mockResolvedValueOnce(
    Response.json({ title: "Conflict" }, { status: 409 }),
  );
  fireEvent.click(screen.getByText("Confirm"));
  expect(await screen.findByRole("alert")).toHaveTextContent(
    "This order changed",
  );
  expect(await screen.findByText("Complete")).toBeVisible();
});
it("displays reconnecting and reconciles missed events", async () => {
  act(() => hub.onreconnecting.mock.calls[0][0]());
  expect(screen.getByText("Reconnecting…")).toBeVisible();
  rows = [{ ...first, status: "preparing" }];
  act(() => hub.onreconnected.mock.calls[0][0]());
  await screen.findByText("Mark ready");
  expect(screen.getByText("Live")).toBeVisible();
});
it("restarts with the rotated token after a shared HTTP refresh", async () => {
  expect(hub.url.mock.calls[0][0]).toMatch(/\/hubs\/orders$/);
  expect(await hub.url.mock.calls[0][1].accessTokenFactory()).toBe(
    session(1).accessToken,
  );
  send.mockResolvedValueOnce(Response.json({}, { status: 401 }));
  await act(async () => {
    await api.GET("/orders");
  });
  await waitFor(() => expect(hub.start).toHaveBeenCalledTimes(2));
  expect(hub.stop).toHaveBeenCalledTimes(1);
  expect(await hub.url.mock.calls[1][1].accessTokenFactory()).toBe(
    session(2).accessToken,
  );
});

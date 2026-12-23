vi.mock("../orders/live", () => ({ connectOrders: () => () => {} }));
import { it, expect, vi, afterEach, beforeEach } from "vitest";
import {
  render,
  screen,
  fireEvent,
  cleanup,
  waitFor,
} from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import "../../i18n";
import { App } from "../../routes/App";
import { login, logout, snapshot, restore } from "./session";
import { api } from "../../api/client";
vi.hoisted(() => {
  for (const key of ["localStorage", "sessionStorage"]) {
    const map = new Map<string, string>();
    vi.stubGlobal(key, {
      getItem: (k: string) => map.get(k) ?? null,
      setItem: (k: string, v: string) => map.set(k, v),
      removeItem: (k: string) => map.delete(k),
    });
  }
});
const send = vi.fn<(request: Request) => Promise<Response>>();
const credentials = {
  tenantSlug: "cafe",
  email: "test@example.invalid",
  password: "test",
};
function pair(role: string | string[] = "Owner", version = 1) {
  return {
    accessToken:
      "header." +
      btoa(
        JSON.stringify({ sub: "user", tenant_id: "tenant", role, version }),
      ) +
      ".signature",
    refreshToken: "refresh-" + version,
  };
}
const expired = () =>
  Response.json({ message: "private reason" }, { status: 401 });
beforeEach(() => {
  vi.stubGlobal("fetch", send);
  send
    .mockReset()
    .mockImplementation(async (request) =>
      Response.json(
        request.url.endsWith("/menu/categories") ? [] : { items: [] },
      ),
    );
});
afterEach(async () => {
  cleanup();
  await logout();
});
function mount() {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={["/menu"]}>
        <App />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}
async function signIn() {
  fireEvent.change(await screen.findByLabelText("Restaurant slug"), {
    target: { value: credentials.tenantSlug },
  });
  fireEvent.change(screen.getByLabelText("Email address"), {
    target: { value: credentials.email },
  });
  fireEvent.change(screen.getByLabelText("Password"), {
    target: { value: credentials.password },
  });
  fireEvent.click(screen.getByText("Sign in"));
}
it.each(["Owner", "Manager", "Staff"])(
  "guards direct menu visits for %s",
  async (role) => {
    send.mockResolvedValueOnce(Response.json(pair([role])));
    mount();
    await signIn();
    await screen.findByText("No results yet.");
    expect(screen.queryByText("Menu") !== null).toBe(role !== "Staff");
    expect(screen.getByRole("link", { name: "Orders" })).toBeTruthy();
    expect(send.mock.calls.map(([r]) => new URL(r.url).pathname)).toEqual([
      "/auth/login",
      ...(role === "Staff" ? ["/orders"] : ["/menu/items", "/menu/categories"]),
    ]);
    expect(sessionStorage.getItem("servesphere.refresh")).toBe("refresh-1");
    fireEvent.click(screen.getByText("Sign out"));
    await screen.findByText("Sign in");
    expect(sessionStorage.getItem("servesphere.refresh")).toBeNull();
    const last = send.mock.calls.at(-1)![0];
    expect(last.url).toContain("/auth/logout");
    expect(await last.json()).toEqual({ refreshToken: "refresh-1" });
  },
);
it("validates fields before submitting", async () => {
  mount();
  fireEvent.click(await screen.findByText("Sign in"));
  await screen.findByText("Enter a valid email address.");
  expect(send).not.toHaveBeenCalled();
});
it.each([401, 500])("shows only a generic message for %s", async (status) => {
  send.mockResolvedValueOnce(
    Response.json({ message: "private reason" }, { status }),
  );
  mount();
  await signIn();
  expect((await screen.findByRole("alert")).textContent).toBe(
    "Could not sign in. Check your details and connection.",
  );
  expect(send).toHaveBeenCalledTimes(1);
});
it("shares one refresh and retries both requests with the rotated token", async () => {
  send
    .mockResolvedValueOnce(Response.json(pair()))
    .mockResolvedValueOnce(expired())
    .mockResolvedValueOnce(expired())
    .mockResolvedValueOnce(Response.json(pair("Owner", 2)));
  await login(credentials);
  const results = await Promise.all([
    api.GET("/orders"),
    api.GET("/menu/items"),
  ]);
  expect(results.every((result) => result.response.ok)).toBe(true);
  expect(
    send.mock.calls.filter(([r]) => r.url.endsWith("/auth/refresh")),
  ).toHaveLength(1);
  expect(send).toHaveBeenCalledTimes(6);
  for (const [r] of send.mock.calls.slice(-2))
    expect(r.headers.get("Authorization")).toBe(
      "Bearer " + pair("Owner", 2).accessToken,
    );
  expect(sessionStorage.getItem("servesphere.refresh")).toBe("refresh-2");
});
it("clears the session on failed refresh", async () => {
  send
    .mockResolvedValueOnce(Response.json(pair()))
    .mockResolvedValueOnce(expired())
    .mockResolvedValueOnce(expired());
  await login(credentials);
  await api.GET("/orders");
  expect(snapshot()).toBeNull();
  expect(sessionStorage.getItem("servesphere.refresh")).toBeNull();
  expect(send).toHaveBeenCalledTimes(3);
});
it("does not revive a signed-out session after a delayed refresh", async () => {
  let finish!: (response: Response) => void;
  send.mockImplementationOnce(
    () =>
      new Promise((resolve) => {
        finish = resolve;
      }),
  );
  sessionStorage.setItem("servesphere.refresh", "refresh-1");
  const restoring = restore();
  await waitFor(() => expect(send).toHaveBeenCalledTimes(1));
  await logout();
  finish(Response.json(pair("Owner", 2)));
  await restoring;
  expect(snapshot()).toBeNull();
  expect(sessionStorage.getItem("servesphere.refresh")).toBeNull();
});

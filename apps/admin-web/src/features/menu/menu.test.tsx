import { vi, it, expect, beforeEach, afterEach } from "vitest";
import {
  render,
  screen,
  fireEvent,
  cleanup,
  within,
  waitFor,
} from "@testing-library/react";
import "@testing-library/jest-dom/vitest";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import "../../i18n";
import { Menu } from "./index";
import { login, logout } from "../auth/session";
import type { Item, Category } from "./data";
vi.hoisted(() => {
  for (const name of ["sessionStorage", "localStorage"]) {
    const map = new Map<string, string>();
    vi.stubGlobal(name, {
      getItem: (k: string) => map.get(k) ?? null,
      setItem: (k: string, v: string) => map.set(k, v),
      removeItem: (k: string) => map.delete(k),
    });
  }
});
const category = {
  id: "drinks",
  branchId: "main",
  nameEn: "Drinks",
  nameAr: "مشروبات",
  isActive: true,
  sortOrder: 1,
};
const tea = {
  id: "tea",
  categoryId: "drinks",
  nameEn: "Tea",
  nameAr: "شاي",
  price: 5,
  isAvailable: true,
};
let rows: Item[];
let groups: Category[];
const transport = vi.fn<(request: Request) => Promise<Response>>();
beforeEach(async () => {
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true;
  };
  HTMLDialogElement.prototype.close = function () {
    this.open = false;
  };
  rows = [tea];
  groups = [category];
  transport.mockReset().mockImplementation(async (request) => {
    const path = new URL(request.url).pathname;
    if (path === "/auth/login")
      return Response.json({
        accessToken:
          "a." +
          btoa(JSON.stringify({ tenant_id: "t", sub: "u", role: ["Owner"] })) +
          ".c",
        refreshToken: "test",
      });
    if (path === "/menu/branches")
      return Response.json([{ id: "main", name: "Main" }]);
    if (request.method === "GET")
      return Response.json(
        path === "/menu/categories"
          ? groups
          : { items: rows, totalCount: rows.length },
      );
    if (request.method === "DELETE") rows = [];
    if (request.method === "POST")
      rows.push({ id: "new", ...(await request.json()) });
    if (request.method === "PUT")
      groups = [{ id: "drinks", ...(await request.json()) }];
    return new Response(null, { status: 204 });
  });
  vi.stubGlobal("fetch", transport);
  await login({
    tenantSlug: "cafe",
    email: "test@example.invalid",
    password: "test",
  });
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(
    <QueryClientProvider client={client}>
      <Menu tenant="t" user="u" />
    </QueryClientProvider>,
  );
  await screen.findByText("Tea");
});
afterEach(async () => {
  cleanup();
  await logout();
});
function fill(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}
function click(name: string) {
  fireEvent.click(screen.getByRole("button", { name }));
}
function create() {
  click("Add item");
  fill("English name", "Coffee");
  fill("Arabic name", "قهوة");
  fill("Arabic description", "قهوة عربية بالهيل");
  fill("Category", "drinks");
  fill("Price (AED)", "0");
}
it("round-trips Arabic text and zero AED through create, refetch and edit", async () => {
  create();
  expect(screen.getByLabelText("Arabic name")).toHaveAttribute("dir", "rtl");
  expect(screen.getByLabelText("Arabic description")).toHaveAttribute(
    "dir",
    "rtl",
  );
  click("Save");
  const name = await screen.findByText("قهوة");
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  fireEvent.click(within(name.closest("li")!).getByText("Edit"));
  expect(screen.getByLabelText("Arabic description")).toHaveValue(
    "قهوة عربية بالهيل",
  );
  expect(screen.getByLabelText("Price (AED)")).toHaveValue(0);
});
it("rejects negative prices and maps server problem details to fields", async () => {
  create();
  fill("Price (AED)", "-1");
  click("Save");
  expect(screen.getByLabelText("Price (AED)")).toHaveAccessibleDescription(
    /non-negative/,
  );
  expect(
    transport.mock.calls.some(
      ([r]) => r.url.endsWith("/menu/items") && r.method === "POST",
    ),
  ).toBe(false);
  fill("Price (AED)", "10");
  transport.mockResolvedValueOnce(
    Response.json(
      {
        errors: {
          NameAr: ["Duplicate Arabic name"],
          price: ["Invalid amount"],
        },
      },
      { status: 400, headers: { "Content-Type": "application/problem+json" } },
    ),
  );
  click("Save");
  await screen.findByText("Invalid amount");
  expect(screen.getByLabelText("Arabic name")).toHaveAccessibleDescription(
    "Duplicate Arabic name",
  );
  expect(screen.getByLabelText("Price (AED)")).toHaveAccessibleDescription(
    "Invalid amount",
  );
});
it("requires explicit deletion confirmation and refetches", async () => {
  click("Delete");
  click("Cancel");
  expect(transport.mock.calls.some(([r]) => r.method === "DELETE")).toBe(false);
  click("Delete");
  fireEvent.click(within(screen.getByRole("dialog")).getByText("Delete"));
  await screen.findByText("No results yet.");
  expect(
    transport.mock.calls.filter(([r]) => r.method === "DELETE"),
  ).toHaveLength(1);
});
it("loads the branch and preserves Arabic category descriptions", async () => {
  click("Categories");
  click("Edit");
  await screen.findByText("Main");
  fill("Arabic description", "مشروبات ساخنة");
  click("Save");
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  click("Edit");
  expect(screen.getByLabelText("Arabic description")).toHaveValue(
    "مشروبات ساخنة",
  );
});

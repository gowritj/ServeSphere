import { vi } from "vitest";
vi.hoisted(() => {
  const storage = new Map<string, string>();
  vi.stubGlobal("localStorage", {
    getItem: (key: string) => storage.get(key) ?? null,
    setItem: (key: string, value: string) => storage.set(key, value),
  });
});
import { expect, it } from "vitest";
import { render, screen, fireEvent } from "@testing-library/react";
import "@testing-library/jest-dom/vitest";
import { savedLanguage } from "../i18n";
import { Language } from "./Language";
it("switches document language, direction and persisted choice both ways", async () => {
  render(<Language />);
  fireEvent.click(screen.getByRole("button", { name: "العربية" }));
  expect(await screen.findByText("English")).toBeVisible();
  expect(document.documentElement.lang).toBe("ar");
  expect(document.documentElement.dir).toBe("rtl");
  expect(savedLanguage()).toBe("ar");
  fireEvent.click(screen.getByText("English"));
  expect(document.documentElement.lang).toBe("en");
  expect(document.documentElement.dir).toBe("ltr");
  expect(localStorage.getItem("language")).toBe("en");
});

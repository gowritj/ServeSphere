import { api } from "../../api/client";
import type { components } from "../../api/schema";
type Schema = components["schemas"];
export type Item = Schema["MenuItemResponse"];
export type Category = Schema["MenuCategoryResponse"];
export type Entry = Item & Category;
export type Kind = "items" | "categories";
export const size = 10;
export async function categories() {
  const { data } = await api.GET("/menu/categories");
  if (!data) throw new Error("Categories unavailable");
  return data;
}
export async function branches() {
  const { data } = await api.GET("/menu/branches");
  if (!data) throw new Error("Branches unavailable");
  return data;
}
export async function items(page: number, categoryId: string) {
  const { data } = await api.GET("/menu/items", {
    params: {
      query: { page, pageSize: size, categoryId: categoryId || undefined },
    },
  });
  if (!data) throw new Error("Items unavailable");
  return data;
}
type Change =
  | { kind: "items"; body: Schema["MenuItemWriteRequest"]; id?: string }
  | {
      kind: "categories";
      body: Schema["MenuCategoryWriteRequest"];
      id?: string;
    }
  | { kind: Kind; id: string; body?: never };
async function write(change: Change) {
  const { id, body, kind } = change;
  if (!body) {
    const params = { path: { id } };
    return kind === "items"
      ? api.DELETE("/menu/items/{id}", { params })
      : api.DELETE("/menu/categories/{id}", { params });
  }
  if (kind === "items")
    return id
      ? api.PUT("/menu/items/{id}", { params: { path: { id } }, body })
      : api.POST("/menu/items", { body });
  return id
    ? api.PUT("/menu/categories/{id}", { params: { path: { id } }, body })
    : api.POST("/menu/categories", { body });
}
export async function save(change: Change) {
  const { response, error } = await write(change);
  if (!response.ok) throw error ?? new Error("Write failed");
}

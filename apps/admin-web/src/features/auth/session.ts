import createClient from "openapi-fetch";
import { z } from "zod";
import type { paths, components } from "../../api/schema";

export const baseUrl = import.meta.env.VITE_API_URL;
if (!baseUrl) throw new Error("Set VITE_API_URL in .env");
// Auth endpoints must never enter the protected request retry loop.
const auth = createClient<paths>({
  baseUrl,
  credentials: "include",
  fetch: (request) => fetch(request),
});
const key = "servesphere.refresh";
const tokens = z.object({
  accessTokenExpiresAt: z.string().optional(),
  accessToken: z.string().min(1),
  refreshToken: z.string().min(1),
});
const claims = z.object({
  tenant_id: z.string().min(1),
  sub: z.string().min(1),
  role: z.union([z.string(), z.array(z.string())]),
});
type Session = { tenant: string; user: string; canManage: boolean };
let current: Session | null = null;
let expiresAt = 0;
let access: string | undefined;
let generation = 0;
let pending: Promise<boolean> | undefined;
const listeners = new Set<() => void>();
export function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
export const snapshot = () => current;
function notify() {
  listeners.forEach((listener) => listener());
}
function accept(value: unknown) {
  const { accessToken, refreshToken, accessTokenExpiresAt } =
    tokens.parse(value);
  // Unverified claims drive UI and cache partitioning only. The API checks permissions.
  const payload = accessToken.split(".")[1];
  const { tenant_id, sub, role } = claims.parse(
    JSON.parse(atob(payload.replaceAll("-", "+").replaceAll("_", "/"))),
  );
  const roles = Array.isArray(role) ? role : [role];
  const canManage = roles.includes("Owner") || roles.includes("Manager");
  if (!canManage && !roles.includes("Staff"))
    throw new Error("Unsupported role");
  if (current && (current.tenant !== tenant_id || current.user !== sub))
    throw new Error("Session changed");
  sessionStorage.setItem(key, refreshToken);
  expiresAt = accessTokenExpiresAt ? Date.parse(accessTokenExpiresAt) : 0;
  access = accessToken;
  current = { tenant: tenant_id, user: sub, canManage };
  notify();
}
function clear() {
  generation++;
  pending = undefined;
  access = undefined;
  current = null;
  sessionStorage.removeItem(key);
  notify();
}
export async function login(body: components["schemas"]["LoginRequest"]) {
  const id = ++generation;
  const { data } = await auth.POST("/auth/login", { body });
  if (id === generation) accept(data);
}
async function revoke(refreshToken: string) {
  try {
    await auth.POST("/auth/logout", { body: { refreshToken } });
  } catch {
    // Local sign-out remains effective if the API is offline.
  }
}
export async function logout() {
  const refreshToken = sessionStorage.getItem(key);
  clear();
  if (refreshToken) await revoke(refreshToken);
}
function refresh() {
  if (pending) return pending;
  const refreshToken = sessionStorage.getItem(key);
  if (!refreshToken) {
    clear();
    return Promise.resolve(false);
  }
  const id = generation;
  pending = auth
    .POST("/auth/refresh", { body: { refreshToken } })
    .then(({ data }) => {
      if (id !== generation) {
        const rotated = tokens.safeParse(data);
        if (rotated.success) void revoke(rotated.data.refreshToken);
        return false;
      }
      accept(data);
      return true;
    })
    .catch(() => {
      if (id === generation) clear();
      return false;
    })
    .finally(() => {
      if (id === generation) pending = undefined;
    });
  return pending;
}
export async function restore() {
  if (!current && sessionStorage.getItem(key)) await refresh();
}
export async function protectedFetch(request: Request) {
  const id = generation;
  const originalSession = current;
  const original = access;
  if (!original) throw new Error("Signed out");
  const send = (token: string) => {
    const copy = request.clone();
    copy.headers.set("Authorization", "Bearer " + token);
    return fetch(copy);
  };
  const response = await send(original);
  if (response.status !== 401 || id !== generation) return response;
  // A delayed 401 may belong to a token another request already replaced.
  if (originalSession === current) await refresh();
  if (id !== generation || !access) return response;
  const retried = await send(access);
  if (retried.status === 401 && id === generation) clear();
  return retried;
}

// SignalR requests a token for negotiation and each reconnect.
export async function hubToken() {
  if (pending) await pending;
  else if (access && expiresAt && expiresAt <= Date.now() + 15000)
    await refresh();
  if (!access) throw new Error("Signed out");
  return access;
}

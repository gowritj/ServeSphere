import createClient from "openapi-fetch";
import type { paths } from "./schema";
import { baseUrl, protectedFetch } from "../features/auth/session";
export const api = createClient<paths>({
  baseUrl,
  credentials: "include",
  fetch: protectedFetch,
});

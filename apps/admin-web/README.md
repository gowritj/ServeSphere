# ServeSphere Admin

Use Node 22.12+ and run `npm ci`. Copy `.env.example` to `.env` and set `VITE_API_URL` to the API origin. Vite exposes this value publicly. Keep credentials out of it.

Run `npm run dev` at http://localhost:5173. The API accepts this origin by default. Set the API configuration array `Cors:AllowedOrigins` to replace it, for example via `Cors__AllowedOrigins__0`.

With the core API running in Development, run `npm run generate:api` to refresh the types from `/swagger/v1/swagger.json`. Run `npm run format`, `npm run lint`, `npm test` and `npm run build` to verify changes.

Sign in with an existing restaurant account. The orders board tracks active orders over SignalR and reloads after reconnecting. Menu items and categories are paginated. Access tokens stay in memory. Only the rotating refresh token is stored in sessionStorage. Reloading restores the session using /auth/refresh. Staff can view orders. Managers and owners can also view the menu.

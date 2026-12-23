import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import tailwind from "@tailwindcss/vite";
export default defineConfig({
  plugins: [react(), tailwind()],
  server: { strictPort: true },
  test: {
    environment: "jsdom",
    env: { VITE_API_URL: "http://localhost:5115" },
  },
});

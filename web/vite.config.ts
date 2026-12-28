import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  // In development the browser talks only to Vite, which forwards /api. No CORS needed.
  server: { proxy: { "/api": "http://localhost:5080" } },
  test: { environment: "jsdom" },
});

import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true, // Geliştirmede davet bağlantıları bu adrese kurulur (App:BaseUrl).
    proxy: { "/api": "http://localhost:5000" },
  },
  build: {
    // Sayfaların güvenlik başlığı data: adreslerine izin vermez.
    assetsInlineLimit: 0,
  },
  test: {
    environment: "jsdom",
    setupFiles: "./src/test/setup.ts",
    restoreMocks: true,
    unstubGlobals: true,
  },
});

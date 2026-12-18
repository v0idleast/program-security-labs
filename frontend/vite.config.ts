import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

const backendUrl = process.env.STUDYFORGE_API_URL ?? 'http://localhost:5080'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    strictPort: true,
    // The SPA always calls relative /api/* URLs; in development Vite forwards them to ASP.NET Core.
    proxy: {
      '/api': { target: backendUrl, changeOrigin: true, xfwd: true }, // xfwd: the server logs and limits by the visitor's address
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
})

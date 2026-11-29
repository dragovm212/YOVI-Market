import { fileURLToPath } from 'node:url';
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwind from '@tailwindcss/vite';

export default defineConfig({
  base: '/ui/',
  plugins: [react(), tailwind()],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  build: { outDir: '../src/MiniMarket.API/wwwroot/ui', emptyOutDir: true },
  server: { proxy: { '/api': 'http://127.0.0.1:5075', '/yovi-logo.png': 'http://127.0.0.1:5075' } },
});

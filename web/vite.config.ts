import { defineConfig } from 'vite';

export default defineConfig({
  build: { outDir: '../src/Reservations.Api/wwwroot', emptyOutDir: true },
  server: { proxy: { '/api': 'http://localhost:5257' } },
});

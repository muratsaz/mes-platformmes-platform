import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  build: {
    rollupOptions: {
      output: {
        manualChunks(id) {
          const normalizedId = id.replace(/\\/g, '/');
          if (!normalizedId.includes('/node_modules/')) {
            return undefined;
          }

          if (
            normalizedId.includes('/node_modules/react/') ||
            normalizedId.includes('/node_modules/react-dom/') ||
            normalizedId.includes('/node_modules/react-router-dom/') ||
            normalizedId.includes('/node_modules/react-router/') ||
            normalizedId.includes('/node_modules/scheduler/')
          ) {
            return 'react-vendor';
          }

          if (
            normalizedId.includes('/node_modules/recharts/') ||
            normalizedId.includes('/node_modules/d3-') ||
            normalizedId.includes('/node_modules/victory-vendor/') ||
            normalizedId.includes('/node_modules/decimal.js-light/') ||
            normalizedId.includes('/node_modules/internmap/')
          ) {
            return 'recharts';
          }

          if (normalizedId.includes('/node_modules/@microsoft/signalr/')) {
            return 'signalr';
          }

          if (
            normalizedId.includes('/node_modules/@tanstack/react-query/') ||
            normalizedId.includes('/node_modules/@tanstack/query-core/') ||
            normalizedId.includes('/node_modules/axios/')
          ) {
            return 'query';
          }

          if (normalizedId.includes('/node_modules/lucide-react/')) {
            return 'icons';
          }

          return undefined;
        },
      },
    },
  },
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5141',
        changeOrigin: true,
      },
      '/hubs': {
        target: 'http://localhost:5141',
        changeOrigin: true,
        ws: true,
      },
    },
  },
});

import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': {
        // Forward /api/books to https://localhost:7065/api/books.
        target: 'https://localhost:7065',

        // Allow the local ASP.NET Core development certificate.
        secure: false,
      },
    },
  },
})
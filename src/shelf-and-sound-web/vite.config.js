import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Resolve the presentation before Vite falls back to the React app.
function servePresentation(server) {
  server.middlewares.use((req, res, next) => {
    const path = req.url?.split('?')[0]
    if (path === '/presentation' || path === '/presentation/') {
      res.writeHead(302, { Location: '/presentation/index.html' })
      res.end()
      return
    }
    next()
  })
}

export default defineConfig({
  plugins: [
    react(),
    {
      name: 'presentation',
      configureServer: servePresentation,
      configurePreviewServer: servePresentation,
    },
  ],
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
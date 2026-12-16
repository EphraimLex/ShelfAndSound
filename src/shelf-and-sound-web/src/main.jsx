import { ReaderProvider } from './ReaderProvider.jsx'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'

// Load Bootstrap first so our custom styles in index.css can override its defaults.
import 'bootstrap/dist/css/bootstrap.min.css'
import './index.css'
import App from './App.jsx'

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <ReaderProvider>
      <App />
    </ReaderProvider>
  </StrictMode>,
)

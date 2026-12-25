import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { App } from './App'
import { I18nProvider } from './i18n/I18nProvider'
import { shouldRetryQuery } from './services/apiClient'
// Self-hosted fonts (Hebrew + Latin subsets load on demand via unicode-range): no render-blocking third-party CSS,
// no visitor IP sent to Google, and the CSP can stay 'self'-only for fonts.
import '@fontsource-variable/heebo'
import '@fontsource-variable/rubik'
import './index.css'

// Start waking the API right away: on the free hosting plan it may be asleep, and this request overlaps the
// boot with downloading and rendering the page instead of starting it only when the first screen asks for data.
void fetch(`${import.meta.env.VITE_API_BASE ?? '/api/v1'}/health`, { cache: 'no-store' }).catch(() => undefined)

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      retry: shouldRetryQuery,
    },
  },
})

const rootElement = document.getElementById('root')
if (!rootElement) throw new Error('Root element #root not found')

createRoot(rootElement).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <I18nProvider>
        <App />
      </I18nProvider>
    </QueryClientProvider>
  </StrictMode>,
)

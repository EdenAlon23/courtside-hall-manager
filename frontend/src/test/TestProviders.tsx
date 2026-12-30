import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { MemoryRouter } from 'react-router'
import { AuthContext, type AuthContextValue } from '../context/authContextValue'

interface ProvidersProps {
  auth: AuthContextValue
  path?: string
  client?: QueryClient
  children: ReactNode
}

/** Router, query cache and a fixed session, for tests that render a page or the shell. */
export function TestProviders({ auth, path = '/', client, children }: ProvidersProps) {
  return (
    <QueryClientProvider client={client ?? new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })}>
      <MemoryRouter initialEntries={[path]}>
        <AuthContext value={auth}>{children}</AuthContext>
      </MemoryRouter>
    </QueryClientProvider>
  )
}

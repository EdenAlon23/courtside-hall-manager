import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { ApiStatusBadge } from './ApiStatusBadge'

function renderWithQuery(ui: React.ReactElement) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>)
}

describe('ApiStatusBadge', () => {
  afterEach(() => vi.restoreAllMocks())

  it('shows the waking-up state while the API is loading', () => {
    vi.spyOn(globalThis, 'fetch').mockReturnValue(new Promise(() => {}))
    renderWithQuery(<ApiStatusBadge />)
    expect(screen.getByRole('status')).toHaveTextContent('מעיר את השרת')
  })

  it('shows the version once the API answers', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(
        JSON.stringify({
          name: 'Courtside API',
          version: '1.2.3',
          environment: 'Test',
          serverTimeUtc: '2026-12-08T18:00:00Z',
          hallLocalTime: '2026-12-08T20:00:00+02:00',
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } },
      ),
    )
    renderWithQuery(<ApiStatusBadge />)
    expect(await screen.findByText(/גרסה 1\.2\.3/)).toBeInTheDocument()
  })
})

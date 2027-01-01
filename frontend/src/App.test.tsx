import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import { App } from './App'
import { authService } from './services/authService'
import { userWith } from './test/fixtures'
import { setSessionHint } from './utils/sessionHint'

// The route guards, with the real router and session.

vi.mock('./services/authService', () => ({ authService: { refresh: vi.fn() } }))
vi.mock('./services/bookingService', () => ({ bookingService: { list: vi.fn().mockResolvedValue([]) } }))
vi.mock('./services/homeService', () => ({ homeService: { summary: vi.fn().mockRejectedValue(new Error('not needed')) } }))
vi.mock('./services/courtService', () => ({
  courtService: { list: vi.fn().mockResolvedValue([]), getSettings: vi.fn().mockRejectedValue(new Error('not needed')) },
}))

afterEach(() => {
  setSessionHint(false)
  window.history.replaceState(null, '', '/')
})

it('opens /bookings for a player', async () => {
  setSessionHint(true)
  window.history.replaceState(null, '', '/bookings')
  vi.mocked(authService.refresh).mockResolvedValue({ accessToken: 'x', accessTokenExpiresAt: '2099-01-01T00:00:00Z', user: userWith('Player') })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <App />
    </QueryClientProvider>,
  )
  expect(await screen.findByRole('heading', { level: 1, name: 'ההזמנות שלי' })).toBeInTheDocument()
  expect(window.location.pathname).toBe('/bookings')
})

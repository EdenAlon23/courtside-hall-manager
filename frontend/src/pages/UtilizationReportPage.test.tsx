import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { AuthProvider } from '../context/AuthContext'
import type { User } from '../models/auth'
import type { Court } from '../models/court'
import type { UtilizationReport } from '../models/report'
import { UtilizationReportPage } from './UtilizationReportPage'

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

const admin: User = { id: 'u1', fullName: 'מנהל', email: 'admin@example.com', phone: null, role: 'Admin', isActive: true }
const session = (user: User) => ({ accessToken: 'token', accessTokenExpiresAt: '2030-01-01T00:00:00Z', user })

const courts: Court[] = [
  {
    id: 'c1',
    name: 'מגרש 1',
    description: null,
    hourlyRate: 180,
    peakHourlyRate: null,
    isActive: true,
    sortOrder: 1,
    allowsHalfBooking: true,
  },
]

const fullReport: UtilizationReport = {
  from: '2027-01-01',
  to: '2027-01-31',
  total: { bookedHours: 310.5, availableHours: 1488, utilization: 0.2087 },
  courts: [{ courtId: 'c1', courtName: 'מגרש 1', bookedHours: 120, availableHours: 496, utilization: 0.2419 }],
  cells: [
    { dayOfWeek: 'Sunday', hour: 18, bookedHours: 9.5, availableHours: 15, utilization: 0.6333 },
    { dayOfWeek: 'Sunday', hour: 7, bookedHours: 0, availableHours: 15, utilization: 0 },
  ],
}

/** A signed-in admin: the silent refresh on mount returns the admin, then every other call is answered by `handler`. */
function renderSignedIn(handler: (url: string) => Response) {
  window.localStorage.setItem('cs_session_hint', '1')
  const fetchSpy = vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
    const url = String(input)
    if (url.endsWith('/auth/refresh')) return Promise.resolve(json(session(admin)))
    return Promise.resolve(handler(url))
  })
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter>
        <AuthProvider>
          <UtilizationReportPage />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return fetchSpy
}

describe('UtilizationReportPage', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
  })

  it('shows the total utilization, the per-court list and the busiest/quietest sentence', async () => {
    renderSignedIn((url) => {
      if (url.includes('/courts')) return json(courts)
      if (url.includes('/reports/utilization')) return json(fullReport)
      return json({})
    })

    expect(await screen.findByText('20.9%')).toBeInTheDocument()
    const courtsList = screen.getByRole('heading', { name: 'ניצולת לפי מגרש' }).closest('section') as HTMLElement
    expect(within(courtsList).getByText('מגרש 1')).toBeInTheDocument()
    expect(within(courtsList).getByText('24.2%')).toBeInTheDocument()
    expect(screen.getByText(/השעה העמוסה ביותר היא ראשון/)).toBeInTheDocument()
    expect(screen.queryByText('אין הזמנות מאושרות בטווח הזה.')).not.toBeInTheDocument()
  })

  it('shows a message for a range without any bookings', async () => {
    const empty: UtilizationReport = {
      ...fullReport,
      total: { bookedHours: 0, availableHours: 1488, utilization: 0 },
      courts: [{ courtId: 'c1', courtName: 'מגרש 1', bookedHours: 0, availableHours: 496, utilization: 0 }],
      cells: [],
    }
    renderSignedIn((url) => {
      if (url.includes('/courts')) return json(courts)
      if (url.includes('/reports/utilization')) return json(empty)
      return json({})
    })

    expect(await screen.findByText('אין הזמנות מאושרות בטווח הזה.')).toBeInTheDocument()
  })

  it('refetches with the chosen court when the filter changes', async () => {
    const fetchSpy = renderSignedIn((url) => {
      if (url.includes('/courts')) return json(courts)
      if (url.includes('/reports/utilization')) return json(fullReport)
      return json({})
    })

    await screen.findByText('20.9%')
    await userEvent.selectOptions(screen.getByLabelText('מגרש'), 'מגרש 1')

    await waitFor(() =>
      expect(fetchSpy.mock.calls.some(([input]) => String(input).includes('/reports/utilization') && String(input).includes('courtId=c1'))).toBe(
        true,
      ),
    )
  })

  it('switches to the next-7-days range', async () => {
    renderSignedIn((url) => {
      if (url.includes('/courts')) return json(courts)
      if (url.includes('/reports/utilization')) return json(fullReport)
      return json({})
    })

    await screen.findByText('20.9%')
    expect(screen.getByRole('button', { name: '30 הימים האחרונים' })).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(screen.getByRole('button', { name: '7 הימים הקרובים' }))

    expect(screen.getByRole('button', { name: '7 הימים הקרובים' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('shows an error message when the report fails to load', async () => {
    renderSignedIn((url) => {
      if (url.includes('/courts')) return json(courts)
      return json({ title: 'Server error' }, 500)
    })

    expect(await screen.findByRole('alert')).toBeInTheDocument()
  })
})

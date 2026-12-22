import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useSearchParams } from 'react-router'
import { AuthProvider } from '../context/AuthContext'
import type { Availability, WeekAvailability } from '../models/booking'
import type { Court, HallSettings } from '../models/court'
import { bookingService } from '../services/bookingService'
import { courtService } from '../services/courtService'
import { addDays } from '../utils/hallTime'
import { CalendarPage } from './CalendarPage'

// `week-availability.md`: the day/week switch and the date are kept in the URL, so a reload and the back button work.

vi.mock('../services/bookingService', () => ({
  bookingService: {
    availability: vi.fn(),
    weekAvailability: vi.fn(),
    list: vi.fn(),
    teams: vi.fn(),
    create: vi.fn(),
    createSeries: vi.fn(),
  },
}))
vi.mock('../services/courtService', () => ({
  courtService: {
    list: vi.fn(),
    getSettings: vi.fn(),
    holidays: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
    updateSettings: vi.fn(),
  },
}))

const availability = vi.mocked(bookingService.availability)
const weekAvailability = vi.mocked(bookingService.weekAvailability)
const list = vi.mocked(bookingService.list)
const teams = vi.mocked(bookingService.teams)
const courtsList = vi.mocked(courtService.list)
const getSettings = vi.mocked(courtService.getSettings)
const holidays = vi.mocked(courtService.holidays)

const court: Court = {
  id: 'c1',
  name: 'מגרש 1',
  description: null,
  hourlyRate: 100,
  peakHourlyRate: null,
  isActive: true,
  sortOrder: 1,
  allowsHalfBooking: true,
}

const settings: HallSettings = {
  name: 'אולם',
  timeZoneId: 'Asia/Jerusalem',
  openTime: '08:00:00',
  closeTime: '23:00:00',
  slotMinutes: 60,
  minBookingMinutes: 60,
  cancellationHours: 24,
  requiresApproval: false,
  peakStart: null,
  peakEnd: null,
}

const dayAvailability: Availability = {
  date: '2027-01-05',
  slotMinutes: 60,
  minBookingMinutes: 60,
  courts: [{ courtId: 'c1', courtName: 'מגרש 1', allowsHalfBooking: true, slots: [] }],
}

const weekStart = '2027-01-03'
function weekFixture(): WeekAvailability {
  return {
    start: weekStart,
    courtId: 'c1',
    courtName: 'מגרש 1',
    allowsHalfBooking: true,
    days: Array.from({ length: 7 }, (_, i) => ({ date: addDays(weekStart, i), hours: [{ hour: 8, status: 'Free' }] })),
  }
}

/** Surfaces the `view`/`date` query params so tests can assert on the URL without depending on param order. */
function LocationProbe() {
  const [params] = useSearchParams()
  return (
    <div>
      <output data-testid="param-view">{params.get('view') ?? ''}</output>
      <output data-testid="param-date">{params.get('date') ?? ''}</output>
    </div>
  )
}

function renderCalendar(initialEntry: string) {
  availability.mockResolvedValue(dayAvailability)
  weekAvailability.mockResolvedValue(weekFixture())
  list.mockResolvedValue([])
  teams.mockResolvedValue([])
  courtsList.mockResolvedValue([court])
  getSettings.mockResolvedValue(settings)
  holidays.mockResolvedValue([])

  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[initialEntry]}>
        <AuthProvider>
          <Routes>
            <Route
              path="/calendar"
              element={
                <>
                  <CalendarPage />
                  <LocationProbe />
                </>
              }
            />
          </Routes>
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('CalendarPage view switch and URL', () => {
  afterEach(() => {
    vi.clearAllMocks()
    window.localStorage.clear()
  })

  it('defaults to the day view, with no `view` param in the URL', async () => {
    renderCalendar('/calendar?date=2027-01-05')

    expect(screen.getByRole('tab', { name: 'יום' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'שבוע' })).toHaveAttribute('aria-selected', 'false')
    expect(await screen.findByRole('button', { name: 'היום הקודם' })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.getByTestId('param-view')).toHaveTextContent('')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-05')
  })

  it('switching to week view updates the URL and shows the week table', async () => {
    const user = userEvent.setup()
    renderCalendar('/calendar?date=2027-01-05')
    expect(await screen.findByRole('button', { name: 'היום הקודם' })).toBeInTheDocument()

    await user.click(screen.getByRole('tab', { name: 'שבוע' }))

    expect(await screen.findByRole('table')).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'שבוע' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.queryByRole('button', { name: 'היום הקודם' })).not.toBeInTheDocument()
    // Tuesday 2027-01-05 belongs to the week that starts Sunday 2027-01-03.
    expect(screen.getByTestId('param-view')).toHaveTextContent('week')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-03')
  })

  it('lands directly in week view when the URL already has view=week', async () => {
    renderCalendar('/calendar?view=week&date=2027-01-03')

    expect(screen.getByRole('tab', { name: 'שבוע' })).toHaveAttribute('aria-selected', 'true')
    expect(await screen.findByRole('table')).toBeInTheDocument()
    expect(screen.getByLabelText('מגרש')).toBeInTheDocument()
    expect(screen.getByTestId('param-view')).toHaveTextContent('week')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-03')
  })

  it('switching back to day view drops the `view` param but keeps the date', async () => {
    const user = userEvent.setup()
    renderCalendar('/calendar?view=week&date=2027-01-03')
    await screen.findByRole('table')

    await user.click(screen.getByRole('tab', { name: 'יום' }))

    expect(await screen.findByRole('button', { name: 'היום הקודם' })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.getByTestId('param-view')).toHaveTextContent('')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-03')
  })

  it('opens the day view (date in the URL, `view` dropped) when a free week cell is clicked', async () => {
    const user = userEvent.setup()
    renderCalendar('/calendar?view=week&date=2027-01-03')
    await screen.findByRole('table')

    await user.click(screen.getAllByRole('button', { name: 'פנוי' })[0] as HTMLElement)

    expect(await screen.findByRole('button', { name: 'היום הקודם' })).toBeInTheDocument()
    expect(screen.getByTestId('param-view')).toHaveTextContent('')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-03')
  })
})

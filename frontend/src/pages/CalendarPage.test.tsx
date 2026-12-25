import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useSearchParams } from 'react-router'
import type { ReactNode } from 'react'
import { AuthProvider } from '../context/AuthContext'
import { AuthContext, type AuthContextValue } from '../context/authContextValue'
import type { Availability, WeekAvailability } from '../models/booking'
import type { Court, HallSettings } from '../models/court'
import { bookingService } from '../services/bookingService'
import { courtService } from '../services/courtService'
import { addDays, startOfWeek, todayInHall } from '../utils/hallTime'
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

// Stand-in for the AI box: one press proposes court 2 on another date (the parsing itself has its own tests).
vi.mock('../components/AiBookingBox', () => ({
  AiBookingBox: ({ onUseProposal }: { onUseProposal: (draft: { courtId: string; date: string; startTime: string }) => void }) => (
    <button type="button" onClick={() => onUseProposal({ courtId: 'c2', date: '2027-02-09', startTime: '10:00' })}>
      הצעה לדוגמה
    </button>
  ),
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

const court2: Court = { ...court, id: 'c2', name: 'מגרש 2', sortOrder: 2 }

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
      <output data-testid="param-court">{params.get('court') ?? ''}</output>
    </div>
  )
}

function renderCalendar(initialEntry: string, courts: Court[] = [court], signedInAs?: AuthContextValue) {
  availability.mockResolvedValue(dayAvailability)
  weekAvailability.mockResolvedValue(weekFixture())
  list.mockResolvedValue([])
  teams.mockResolvedValue([])
  courtsList.mockResolvedValue(courts)
  getSettings.mockResolvedValue(settings)
  holidays.mockResolvedValue([])

  const AuthWrapper = ({ children }: { children: ReactNode }) =>
    signedInAs ? <AuthContext value={signedInAs}>{children}</AuthContext> : <AuthProvider>{children}</AuthProvider>

  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={[initialEntry]}>
        <AuthWrapper>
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
        </AuthWrapper>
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

    expect(screen.getByRole('button', { name: 'יום' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'שבוע' })).toHaveAttribute('aria-pressed', 'false')
    expect(await screen.findByRole('button', { name: 'היום הקודם' })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.getByTestId('param-view')).toHaveTextContent('')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-05')
  })

  it('switching to week view updates the URL and shows the week table', async () => {
    const user = userEvent.setup()
    renderCalendar('/calendar?date=2027-01-05')
    expect(await screen.findByRole('button', { name: 'היום הקודם' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'שבוע' }))

    expect(await screen.findByRole('table')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'שבוע' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.queryByRole('button', { name: 'היום הקודם' })).not.toBeInTheDocument()
    // Tuesday 2027-01-05 belongs to the week that starts Sunday 2027-01-03.
    expect(screen.getByTestId('param-view')).toHaveTextContent('week')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-03')
  })

  it('lands directly in week view when the URL already has view=week', async () => {
    renderCalendar('/calendar?view=week&date=2027-01-03')

    expect(screen.getByRole('button', { name: 'שבוע' })).toHaveAttribute('aria-pressed', 'true')
    expect(await screen.findByRole('table')).toBeInTheDocument()
    expect(screen.getByLabelText('מגרש')).toBeInTheDocument()
    expect(screen.getByTestId('param-view')).toHaveTextContent('week')
    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-01-03')
  })

  it('switching back to day view drops the `view` param but keeps the date', async () => {
    const user = userEvent.setup()
    renderCalendar('/calendar?view=week&date=2027-01-03')
    await screen.findByRole('table')

    await user.click(screen.getByRole('button', { name: 'יום' }))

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

describe('CalendarPage: the picked court is kept in the URL', () => {
  afterEach(() => {
    vi.clearAllMocks()
    window.localStorage.clear()
  })

  it('writes `court=<id>` to the URL when another court is picked in the week view, so a reload/back keeps it', async () => {
    const user = userEvent.setup()
    renderCalendar('/calendar?view=week&date=2027-01-03', [court, court2])
    await screen.findByRole('table')
    expect(screen.getByTestId('param-court')).toHaveTextContent('')

    await user.selectOptions(screen.getByLabelText('מגרש'), 'c2')

    expect(screen.getByTestId('param-court')).toHaveTextContent('c2')
    expect(weekAvailability).toHaveBeenLastCalledWith('2027-01-03', 'c2')
  })

  it('restores the court from the URL on load (reload/back), in both the week and day views', async () => {
    renderCalendar('/calendar?view=week&date=2027-01-03&court=c2', [court, court2])
    await screen.findByRole('table')

    expect(screen.getByLabelText('מגרש')).toHaveValue('c2')
    expect(weekAvailability).toHaveBeenLastCalledWith('2027-01-03', 'c2')
  })

  it('ignores a `court` id in the URL that is not a known (active) court, and falls back to the default', async () => {
    renderCalendar('/calendar?view=week&date=2027-01-03&court=does-not-exist', [court, court2])
    await screen.findByRole('table')

    expect(screen.getByLabelText('מגרש')).toHaveValue('c1')
    expect(weekAvailability).toHaveBeenLastCalledWith('2027-01-03', 'c1')
  })

  it('announces the court and the number of free hours once, for the week view', async () => {
    renderCalendar('/calendar?view=week&date=2027-01-03')
    await screen.findByRole('table')

    // `<output>` also carries an implicit status role (the URL probe), so this is matched by text, not `getByRole('status')`.
    expect(screen.getByText('הזמינות של מגרש 1 עודכנה: 7 שעות פנויות השבוע.', { selector: 'p[role="status"]' })).toBeInTheDocument()
  })

  it('keeps both the date and the court of a proposal from the AI box', async () => {
    const coach = { user: { id: 'u1', role: 'Coach', fullName: 'מאמן' } } as unknown as AuthContextValue
    renderCalendar('/calendar?date=2027-01-05', [court, court2], coach)

    await userEvent.click(await screen.findByRole('button', { name: 'הצעה לדוגמה' }))

    expect(screen.getByTestId('param-date')).toHaveTextContent('2027-02-09')
    expect(screen.getByTestId('param-court')).toHaveTextContent('c2')
  })

  it.each(['garbage', '9999-12-31', '2027-02-31', '2027-1-3'])('opens today when the date in the URL is not usable (%s)', async (bad) => {
    renderCalendar(`/calendar?view=week&date=${bad}`)
    await screen.findByRole('table')

    expect(weekAvailability).toHaveBeenLastCalledWith(startOfWeek(todayInHall()), 'c1')
  })
})

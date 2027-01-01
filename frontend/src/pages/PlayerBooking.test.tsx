import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Route, Routes, useLocation } from 'react-router'
import type { User, UserRole } from '../models/auth'
import type { AvailabilitySlot } from '../models/booking'
import { ApiError } from '../services/apiClient'
import { bookingService } from '../services/bookingService'
import { courtService } from '../services/courtService'
import { TestProviders } from '../test/TestProviders'
import { authValue, hallSettings, makeBooking, makeCourt, userWith } from '../test/fixtures'
import { addDays, todayInHall } from '../utils/hallTime'
import { CalendarPage } from './CalendarPage'
import { CourtsPage } from './CourtsPage'
import { HallPage } from './HallPage'
import { LoginPage } from './LoginPage'
import { RegisterPage } from './RegisterPage'

// `player-booking.md`: choosing hours, the button, the court window and the way through signing in.

vi.mock('../services/bookingService', () => ({
  bookingService: { availability: vi.fn(), list: vi.fn(), teams: vi.fn(), create: vi.fn(), preview: vi.fn() },
}))
vi.mock('../services/courtService', () => ({ courtService: { list: vi.fn(), getSettings: vi.fn(), holidays: vi.fn() } }))
vi.mock('../components/AiBookingBox', () => ({ AiBookingBox: () => null }))

const service = vi.mocked(bookingService)
const day = addDays(todayInHall(), 3)

const slots = (date: string, taken: number[]): AvailabilitySlot[] =>
  [18, 19, 20, 21, 22].map((hour) => {
    const isFree = !taken.includes(hour)
    return {
      startLocal: `${date}T${hour}:00:00`,
      endLocal: `${date}T${hour + 1}:00:00`,
      isAvailable: isFree,
      halfAAvailable: isFree,
      halfBAvailable: isFree,
      halfABooked: !isFree,
      halfBBooked: !isFree,
    }
  })

/** What is taken on court 1, per day; court 2 is full. */
let taken: Record<string, number[]>

function Address() {
  const { pathname, search, state } = useLocation()
  return (
    <>
      <output data-testid="address">{pathname + search}</output>
      <output data-testid="from">{(state as { from?: string } | null)?.from ?? ''}</output>
    </>
  )
}

function open(path: string, role: UserRole | null = 'Player', extra = {}) {
  render(
    <TestProviders auth={{ ...authValue(role && userWith(role)), ...extra }} path={path}>
      <Routes>
        <Route path="/calendar" element={<CalendarPage />} />
        <Route path="/courts" element={<CourtsPage />} />
        <Route path="/hall" element={<HallPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
      </Routes>
      <Address />
    </TestProviders>,
  )
}

const App = () => (
  <>
    <Routes>
      <Route path="/calendar" element={<CalendarPage />} />
      <Route path="/login" element={<LoginPage />} />
    </Routes>
    <Address />
  </>
)

/** A session that changes while the page is open: one query cache for the whole test, as in the app. */
const newClient = () => new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })

const address = () => screen.getByTestId('address').textContent
const hour = async (time: string) =>
  within(await screen.findByRole('region', { name: 'מגרש 1' })).findByRole('button', { name: new RegExp(`^${time}`) })
const form = async () => within(await screen.findByRole('dialog', { name: 'הזמנת מגרש' }))
const bar = () => within(screen.getByRole('group', { name: 'השעות שנבחרו' }))

beforeEach(() => {
  taken = {}
  service.availability.mockImplementation((date) =>
    Promise.resolve({
      date,
      slotMinutes: 60,
      minBookingMinutes: 60,
      courts: [
        { courtId: 'c1', courtName: 'מגרש 1', allowsHalfBooking: true, slots: slots(date, taken[date] ?? []) },
        { courtId: 'c2', courtName: 'מגרש 2', allowsHalfBooking: true, slots: slots(date, [18, 19, 20, 21, 22]) },
      ],
    }),
  )
  service.list.mockResolvedValue([])
  service.teams.mockResolvedValue([])
  service.preview.mockRejectedValue(new ApiError(405, 'Not Allowed'))
  vi.mocked(courtService.list).mockResolvedValue([makeCourt(), makeCourt({ id: 'c2', name: 'מגרש 2' })])
  vi.mocked(courtService.getSettings).mockResolvedValue(hallSettings)
  vi.mocked(courtService.holidays).mockResolvedValue([])
})
afterEach(() => vi.resetAllMocks())

describe('choosing hours in the calendar', () => {
  it('books a range as a player, privately, and shows the booking on its day', async () => {
    service.create.mockImplementation(async () => {
      taken[day] = [18, 19, 20]
      return makeBooking({ teamId: null, teamName: null, startLocal: `${day}T18:00:00`, endLocal: `${day}T21:00:00` })
    })
    open(`/calendar?date=${day}`)
    await userEvent.click(await hour('18:00'))
    await userEvent.click(await hour('20:00'))
    expect(bar().getByText(/מגרש 1 · .*18:00–21:00.* · 3 שעות/)).toBeInTheDocument()
    expect(await hour('19:00')).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(bar().getByRole('button', { name: 'להזמנה' }))
    const dialog = await form()
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('18:00')
    expect(dialog.getByLabelText('משך')).toHaveValue('180')
    expect(dialog.queryByLabelText('קבוצה')).not.toBeInTheDocument()
    await userEvent.click(dialog.getByRole('button', { name: 'הזמנה' }))

    expect(await screen.findByText(/ההזמנה נקלטה/)).toBeInTheDocument()
    expect(service.create).toHaveBeenCalledWith(
      expect.objectContaining({ courtId: 'c1', teamId: null, startLocal: `${day}T18:00`, durationMinutes: 180, createTeamEvent: false }),
    )
    expect(service.teams).not.toHaveBeenCalled()
    expect(screen.queryByRole('group', { name: 'השעות שנבחרו' })).not.toBeInTheDocument()
    // Its own hours are taken now, which is not a loss.
    expect(screen.queryByText(/כבר לא פנויות/)).not.toBeInTheDocument()
  })

  it('works with the keyboard, and clearing returns to the hour', async () => {
    open(`/calendar?date=${day}`)
    const start = await hour('18:00')
    start.focus()
    await userEvent.keyboard('{Enter}')
    bar().getByRole('button', { name: 'ניקוי' }).focus()
    await userEvent.keyboard('{Enter}')
    expect(screen.queryByRole('group', { name: 'השעות שנבחרו' })).not.toBeInTheDocument()
    expect(start).toHaveFocus()
  })

  it('clears on another day', async () => {
    open(`/calendar?date=${day}`)
    await userEvent.click(await hour('18:00'))
    await userEvent.click(screen.getByRole('button', { name: 'היום הבא' }))
    expect(screen.queryByRole('group', { name: 'השעות שנבחרו' })).not.toBeInTheDocument()
  })

  it('says so when someone else takes the hours, and keeps the form open with the reason', async () => {
    service.create.mockImplementation(async () => {
      taken[day] = [18]
      throw new ApiError(409, 'taken', undefined, {}, { type: 'x/booking-conflict', alternatives: [] })
    })
    open(`/calendar?date=${day}`)
    await userEvent.click(await hour('18:00'))
    await userEvent.click(bar().getByRole('button', { name: 'להזמנה' }))
    await userEvent.click((await form()).getByRole('button', { name: 'הזמנה' }))
    expect(await screen.findByText('המגרש תפוס בשעות שנבחרו.')).toBeInTheDocument()
    expect(await screen.findByText(/כבר לא פנויות/)).toBeInTheDocument()
  })

  it("shows the server's words when a player has too many bookings, and keeps the selection", async () => {
    const limit = 'כבר יש לך 5 הזמנות עתידיות.'
    service.create.mockRejectedValue(new ApiError(409, limit, undefined, {}, { title: limit }))
    open(`/calendar?date=${day}`)
    await userEvent.click(await hour('18:00'))
    await userEvent.click(bar().getByRole('button', { name: 'להזמנה' }))
    await userEvent.click((await form()).getByRole('button', { name: 'הזמנה' }))
    expect(await screen.findByText(limit)).toBeInTheDocument()
    expect(screen.getByRole('group', { name: 'השעות שנבחרו' })).toBeInTheDocument()
  })
})

describe('the "book a court" button', () => {
  it('opens on the first free time, with a length that fits before the next booking', async () => {
    taken[day] = [18, 20]
    open(`/calendar?date=${day}`)
    await userEvent.click(await screen.findByRole('button', { name: 'הזמנת מגרש' }))
    const dialog = await form()
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('19:00')
    expect(dialog.getByLabelText('משך')).toHaveValue('60')
  })

  it('goes on to the next day when nothing is left, for a coach too', async () => {
    taken[day] = [18, 19, 20, 21, 22]
    open(`/calendar?date=${day}&book=new`, 'Coach')
    const dialog = await form()
    expect(dialog.getByLabelText('תאריך')).toHaveValue(addDays(day, 1))
    expect(dialog.getByLabelText('קבוצה')).toBeInTheDocument()
    await waitFor(() => expect(address()).toBe(`/calendar?date=${day}`))
  })
})

describe('a booking in the address', () => {
  it('opens the form on it and leaves the address', async () => {
    open(`/calendar?court=c1&date=${day}&book=19:00&minutes=180&area=HalfB`)
    const dialog = await form()
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('19:00')
    expect(dialog.getByLabelText('משך')).toHaveValue('180')
    expect(dialog.getByRole('radio', { name: /חצי ב'/ })).toBeChecked()
    await waitFor(() => expect(address()).toBe(`/calendar?court=c1&date=${day}`))
  })

  it('ignores an hour that does not exist', async () => {
    open(`/calendar?date=${day}&book=99:00&minutes=60`)
    await hour('18:00')
    await waitFor(() => expect(address()).toBe(`/calendar?date=${day}`))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('sends a visitor through signing in', async () => {
    open(`/calendar?date=${day}&book=new`, null)
    await waitFor(() => expect(address()).toBe('/login'))
    expect(screen.getByTestId('from')).toHaveTextContent(`/calendar?date=${day}&book=new`)
  })
})

describe('a visitor', () => {
  it('selects, and the choice survives login and register', async () => {
    open(`/calendar?date=${day}`, null, { register: vi.fn().mockResolvedValue(undefined) })
    await userEvent.click(await hour('19:00'))
    await userEvent.click(bar().getByRole('link', { name: 'התחברו כדי להזמין' }))

    const from = `/calendar?${new URLSearchParams({ court: 'c1', date: day, book: '19:00', minutes: '60', area: 'Full' })}`
    expect(screen.getByTestId('from').textContent).toBe(from)
    await userEvent.click(screen.getByRole('link', { name: 'הרשמה' }))
    expect(address()).toBe('/register')
    await userEvent.click(screen.getByRole('link', { name: 'כניסה' }))
    expect(screen.getByTestId('from').textContent).toBe(from)
    await userEvent.click(screen.getByRole('link', { name: 'הרשמה' }))

    await userEvent.type(screen.getByLabelText('שם מלא'), 'דנה כהן')
    await userEvent.type(screen.getByLabelText('מייל'), 'dana@example.com')
    await userEvent.type(screen.getByLabelText('סיסמה'), 'Long-enough-1')
    await userEvent.click(screen.getByRole('checkbox'))
    await userEvent.click(screen.getByRole('button', { name: 'יצירת חשבון' }))
    // This test has no real session, so the calendar sends the visitor to sign in again, still with the choice.
    await waitFor(() => expect(address()).toBe('/login'))
    expect(screen.getByTestId('from').textContent).toBe(from)
  })
})

describe('pressing a court', () => {
  it.each(['/courts', '/hall'])('on %s opens its free hours, and books from there', async (path) => {
    const today = todayInHall()
    const tomorrow = addDays(today, 1)
    taken[today] = [18, 19, 20, 21, 22]
    service.create.mockResolvedValue(makeBooking({ teamId: null, teamName: null }))
    open(path)
    await userEvent.click(await screen.findByRole('button', { name: /^מגרש 1/ }))

    const window = within(await screen.findByRole('dialog', { name: 'מגרש 1' }))
    expect(await window.findByText(/אין שעות פנויות ביום הזה/, { selector: ':not([role="status"])' })).toBeInTheDocument()
    await userEvent.click(within(window.getByRole('list', { name: 'בחירת יום' })).getAllByRole('button')[1] as HTMLElement)
    await userEvent.click(await window.findByRole('button', { name: '20:00' }))
    await userEvent.click(window.getByRole('button', { name: '21:00' }))
    await userEvent.click(window.getByRole('button', { name: 'להזמנה' }))

    const dialog = await form()
    expect(dialog.getByLabelText('תאריך')).toHaveValue(tomorrow)
    expect(dialog.getByLabelText('משך')).toHaveValue('120')
    await userEvent.click(dialog.getByRole('button', { name: 'הזמנה' }))
    expect(await screen.findByText(/ההזמנה נקלטה/)).toBeInTheDocument()
  })

  it('keeps editing a court separate for an admin', async () => {
    open('/courts', 'Admin')
    await userEvent.click((await screen.findAllByRole('button', { name: 'עריכה' }))[0] as HTMLElement)
    expect(screen.queryByRole('dialog', { name: 'מגרש 1' })).not.toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })
})

describe('what is chosen is what is booked', () => {
  const book = async () => {
    service.create.mockResolvedValue(makeBooking({ teamId: null, teamName: null }))
    await userEvent.click(bar().getByRole('button', { name: 'להזמנה' }))
    const dialog = await form()
    const length = (dialog.getByLabelText('משך') as HTMLSelectElement).value
    await userEvent.click(dialog.getByRole('button', { name: 'הזמנה' }))
    await waitFor(() => expect(service.create).toHaveBeenCalledOnce())
    return length
  }

  it('keeps a five-hour range, which is longer than the other forms offer', async () => {
    open(`/calendar?date=${day}`)
    await userEvent.click(await hour('18:00'))
    await userEvent.click(await hour('22:00'))
    expect(await book()).toBe('300')
    expect(service.create).toHaveBeenCalledWith(expect.objectContaining({ startLocal: `${day}T18:00`, durationMinutes: 300 }))
  })

  it('books only the half that is free', async () => {
    service.availability.mockImplementation((date) =>
      Promise.resolve({
        date,
        slotMinutes: 60,
        minBookingMinutes: 60,
        courts: [
          {
            courtId: 'c1',
            courtName: 'מגרש 1',
            allowsHalfBooking: true,
            slots: slots(date, []).map((slot) => ({ ...slot, isAvailable: false, halfBAvailable: false, halfBBooked: true })),
          },
        ],
      }),
    )
    open(`/calendar?date=${day}`)
    const column = within(await screen.findByRole('region', { name: 'מגרש 1' }))
    await userEvent.click(await column.findByRole('button', { name: /^½ פנוי.*19:00/ }))
    await book()
    expect(service.create).toHaveBeenCalledWith(expect.objectContaining({ startLocal: `${day}T19:00`, area: 'HalfA' }))
  })
})

describe('a session that changes', () => {
  it('waits for the session before opening a booking in the address', async () => {
    const path = `/calendar?court=c1&date=${day}&book=18:00&minutes=120&area=Full`
    const client = newClient()
    const view = (auth: ReturnType<typeof authValue>) => (
      <TestProviders auth={auth} path={path} client={client}>
        <App />
      </TestProviders>
    )
    const { rerender } = render(view(authValue(null, 'loading')))
    await hour('18:00')
    expect(address()).toBe(path)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    rerender(view(authValue(userWith('Player'))))
    const dialog = await form()
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('18:00')
    expect(dialog.getByLabelText('משך')).toHaveValue('120')
  })

  it("opens a visitor's choice after signing in with the demo player", async () => {
    const client = newClient()
    function Session() {
      const [user, setUser] = useState<User | null>(null)
      const login = () => {
        setUser(userWith('Player'))
        return Promise.resolve(userWith('Player'))
      }
      return (
        <TestProviders auth={{ ...authValue(user), login }} path={`/calendar?date=${day}`} client={client}>
          <App />
        </TestProviders>
      )
    }
    render(<Session />)
    await userEvent.click(await hour('19:00'))
    await userEvent.click(await hour('21:00'))
    await userEvent.click(bar().getByRole('link', { name: 'התחברו כדי להזמין' }))
    await userEvent.click(screen.getByRole('button', { name: 'שחקן' }))

    const dialog = await form()
    expect(dialog.getByLabelText('תאריך')).toHaveValue(day)
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('19:00')
    expect(dialog.getByLabelText('משך')).toHaveValue('180')
  })

  it('says that the session ended while booking, and keeps the booking in the login link', async () => {
    service.create.mockRejectedValue(new ApiError(401, 'Unauthorized'))
    open(`/calendar?date=${day}`)
    await userEvent.click(await hour('19:00'))
    await userEvent.click(bar().getByRole('button', { name: 'להזמנה' }))
    const dialog = await form()
    await userEvent.click(dialog.getByRole('button', { name: 'הזמנה' }))
    expect(await dialog.findByRole('alert')).toHaveTextContent('החיבור הסתיים')
    await userEvent.click(dialog.getByRole('link', { name: /התחברו שוב/ }))
    expect(address()).toBe('/login')
    expect(screen.getByTestId('from')).toHaveTextContent(`/calendar?court=c1&date=${day}&book=19%3A00&minutes=60&area=Full`)
  })
})

describe('a court in the address', () => {
  it('opens on that court also when it is taken and another one is free', async () => {
    open(`/calendar?court=c2&date=${day}&book=18:00`)
    const dialog = await form()
    expect(dialog.getByLabelText('מגרש')).toHaveValue('c2')
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('18:00')
  })
})

describe('the court window in words', () => {
  it('says how much is free on each day', async () => {
    const today = todayInHall()
    taken[today] = [18, 19, 20, 21, 22]
    open('/courts')
    await userEvent.click(await screen.findByRole('button', { name: /^מגרש 1/ }))
    const window = within(await screen.findByRole('dialog', { name: 'מגרש 1' }))
    const said = () => window.getAllByRole('status').map((status) => status.textContent)
    await waitFor(() => expect(said()).toContain('אין שעות פנויות ביום הזה. נסו יום אחר או מגרש אחר.'))
    await userEvent.click(within(window.getByRole('list', { name: 'בחירת יום' })).getAllByRole('button')[1] as HTMLElement)
    await waitFor(() => expect(said()).toContain('זמן פנוי ביום הזה: 5 שעות'))
  })
})

describe('the hall map', () => {
  it('moves focus to the time when "back to live" disappears', async () => {
    open('/hall')
    const time = await screen.findByRole('slider')
    fireEvent.change(time, { target: { value: '2' } })
    await userEvent.click(screen.getByRole('button', { name: 'חזרה לזמן אמת' }))
    expect(screen.queryByRole('button', { name: 'חזרה לזמן אמת' })).not.toBeInTheDocument()
    expect(time).toHaveFocus()
  })
})

import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { UserRole } from '../models/auth'
import type { HomeSummary } from '../models/home'
import { ApiError } from '../services/apiClient'
import { bookingService } from '../services/bookingService'
import { courtService } from '../services/courtService'
import { homeService } from '../services/homeService'
import { eventService } from '../services/teamService'
import { TestProviders } from '../test/TestProviders'
import { authValue, hallSettings, makeBooking, makeEvent, makeHome, userWith } from '../test/fixtures'
import { HomePage } from './HomePage'

// `home-summary.md`: `/` is the marketing page for visitors and the personal page for a signed-in user.

vi.mock('../services/homeService', () => ({ homeService: { summary: vi.fn() } }))
vi.mock('../services/teamService', () => ({ eventService: { rsvp: vi.fn(), rsvps: vi.fn() }, teamService: {}, messageService: {} }))
vi.mock('../services/bookingService', () => ({ bookingService: { list: vi.fn() } }))
vi.mock('../services/courtService', () => ({ courtService: { getSettings: vi.fn() } }))

const summary = vi.mocked(homeService.summary)
const rsvp = vi.mocked(eventService.rsvp)

function renderHome(role: UserRole, home: HomeSummary | Error) {
  if (home instanceof Error) summary.mockRejectedValue(home)
  else summary.mockResolvedValue(home)
  render(
    <TestProviders auth={authValue(userWith(role))}>
      <HomePage />
    </TestProviders>,
  )
}

/** The accessible name of a tile starts with its number. */
const tile = (label: RegExp) => screen.findByRole('link', { name: label })

beforeEach(() => {
  vi.mocked(courtService.getSettings).mockResolvedValue(hallSettings)
  vi.mocked(bookingService.list).mockResolvedValue([])
})
afterEach(() => vi.resetAllMocks())

describe('HomePage: who sees what', () => {
  it('shows the marketing page to a visitor, without asking for a personal summary', () => {
    render(
      <TestProviders auth={authValue(null)}>
        <HomePage />
      </TestProviders>,
    )
    expect(screen.getByRole('link', { name: 'כניסה לדמו' })).toBeInTheDocument()
    expect(summary).not.toHaveBeenCalled()
  })

  it('does not flash the marketing page while a session is being restored', () => {
    render(
      <TestProviders auth={authValue(null, 'loading')}>
        <HomePage />
      </TestProviders>,
    )
    expect(screen.getByRole('status')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'כניסה לדמו' })).not.toBeInTheDocument()
  })
})

describe('HomePage for a player', () => {
  it('greets by first name with the date, and shows the next event and what is waiting', async () => {
    renderHome('Player', makeHome({ nextEvent: makeEvent(), eventsAwaitingMyAnswer: 3, unreadMessages: 2 }))

    expect(await screen.findByRole('heading', { level: 1, name: 'שלום, דנה' })).toBeInTheDocument()
    expect(await screen.findByText('אימון כוח')).toBeInTheDocument()
    expect(screen.getByText(/5 בינואר/, { selector: 'header p' })).toBeInTheDocument()
    // The next event is one of the 3 and has its buttons right here, so 2 more are waiting.
    expect(await tile(/^2.*אירועים נוספים.*מחכה לטיפול/)).toHaveAttribute('href', '/schedule')
    expect(await tile(/^2.*הודעות שלא נקראו.*מחכה לטיפול/)).toHaveAttribute('href', '/inbox')
  })

  it('keeps a tile with nothing waiting calm', async () => {
    renderHome('Player', makeHome())
    expect(await tile(/^0.*הודעות שלא נקראו/)).not.toHaveTextContent('מחכה לטיפול')
    expect(screen.getByText('אין אירועים ב-30 הימים הקרובים.')).toBeInTheDocument()
  })

  it('shows the answer at once, keeps focus, and rolls back with a message when the server refuses', async () => {
    let refuse: (error: Error) => void = () => undefined
    rsvp.mockReturnValue(new Promise((_, reject) => (refuse = reject)))
    renderHome('Player', makeHome({ nextEvent: makeEvent(), eventsAwaitingMyAnswer: 1 }))

    const going = await screen.findByRole('button', { name: 'מגיע/ה' })
    await userEvent.click(going)

    await waitFor(() => expect(going).toHaveAttribute('aria-pressed', 'true'))
    expect(going).toBeEnabled()
    expect(going).toHaveFocus()
    expect(await tile(/^0.*אירועים נוספים/)).toBeInTheDocument()

    const changed = 'שעת האירוע השתנתה. בדקו את השעה החדשה וענו שוב.'
    refuse(new ApiError(409, changed, undefined, {}, { title: changed }))

    expect(await screen.findByRole('alert')).toHaveTextContent(changed)
    await waitFor(() => expect(summary).toHaveBeenCalledTimes(2))
    expect(going).toHaveAttribute('aria-pressed', 'false')
    expect(going).toHaveFocus()
  })
})

describe('HomePage for a player: booking a court', () => {
  it('has the button even when the summary does not load, and the shortcuts to book and to my bookings', async () => {
    renderHome('Player', new ApiError(500, 'boom'))
    const links = await screen.findAllByRole('link', { name: 'הזמנת מגרש' })
    expect(links.map((link) => link.getAttribute('href'))).toContain('/calendar?book=new')
    const shortcuts = within(screen.getByRole('navigation', { name: 'קיצורי דרך' }))
    expect(shortcuts.getByRole('link', { name: 'הזמנת מגרש' })).toHaveAttribute('href', '/calendar?book=new')
    expect(shortcuts.getByRole('link', { name: 'ההזמנות שלי' })).toHaveAttribute('href', '/bookings')
  })

  it('lists the next three bookings that are still on, soonest first', async () => {
    const on = (day: number, overrides = {}) =>
      makeBooking({
        id: `d${day}`,
        teamId: null,
        teamName: null,
        startUtc: `2099-01-0${day}T18:00:00Z`,
        endUtc: `2099-01-0${day}T20:00:00Z`,
        startLocal: `2099-01-0${day}T20:00:00`,
        endLocal: `2099-01-0${day}T22:00:00`,
        ...overrides,
      })
    vi.mocked(bookingService.list).mockResolvedValue([on(5), on(4), on(1, { status: 'Cancelled' }), on(3), on(2, { status: 'Pending' })])
    renderHome('Player', makeHome())
    const section = within(await screen.findByRole('region', { name: 'ההזמנות הבאות שלך' }))
    await waitFor(() => expect(section.getAllByRole('listitem')).toHaveLength(3))
    expect(section.getAllByRole('listitem').map((row) => /\d+ בינואר/.exec(row.textContent ?? '')?.[0])).toEqual(['2 בינואר', '3 בינואר', '4 בינואר'])
  })
})

describe('HomePage for a coach', () => {
  it('shows the week tiles, today in time order and the next event with who is coming', async () => {
    renderHome(
      'Coach',
      makeHome({
        coach: { teamCount: 2, upcomingBookings: 4, missingAnswers: 9 },
        todayBookings: [makeBooking(), makeBooking({ id: 'b2', status: 'Pending', teamName: 'מכבי', area: 'HalfA' })],
        nextEvent: makeEvent(),
      }),
    )

    expect(await tile(/^4.*הזמנות השבוע/)).toHaveAttribute('href', '/bookings')
    expect(await tile(/^9.*תשובות הגעה חסרות.*מחכה לטיפול/)).toHaveAttribute('href', '/teams')
    expect(await tile(/^2.*הקבוצות שלי/)).toHaveAttribute('href', '/teams')
    const today = within(screen.getByRole('region', { name: 'ההזמנות של היום' })).getAllByRole('listitem')
    expect(today).toHaveLength(2)
    expect(today[1]).toHaveTextContent(/מכבי.*חצי א'.*ממתין לאישור/)
    expect(screen.getByRole('button', { name: /מי מגיע:.*1 מגיעים.*4 לא ענו/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'ביטול אירוע' })).not.toBeInTheDocument()
  })

  it('offers to book a court on an empty day', async () => {
    renderHome('Coach', makeHome({ coach: { teamCount: 0, upcomingBookings: 0, missingAnswers: 0 } }))
    const today = within(await screen.findByRole('region', { name: 'ההזמנות של היום' }))
    expect(today.getByText('אין הזמנות היום.')).toBeInTheDocument()
    expect(today.getByRole('link', { name: 'הזמנת מגרש' })).toHaveAttribute('href', '/calendar?book=new')
  })
})

describe('HomePage for an admin', () => {
  const admin = { pendingApprovals: 0, outstandingTotal: 1760, outstandingCount: 5, todayUtilization: 0.21, weekUtilization: 0.14 }

  it('shows approvals, debts and utilization, and groups today by court', async () => {
    renderHome(
      'Admin',
      makeHome({ admin, todayBookings: [makeBooking({ courtId: 'c2', courtName: 'מגרש 2' }), makeBooking({ id: 'b2' })] }),
    )

    const approvals = await tile(/^0.*הזמנות שמחכות לאישור/)
    expect(approvals).toHaveAttribute('href', '/bookings')
    expect(approvals).not.toHaveTextContent('מחכה לטיפול')
    const debts = await tile(/חובות פתוחים.*5.*מחכה לטיפול/)
    expect(debts).toHaveAttribute('href', '/admin/payments')
    expect(debts).toHaveTextContent('1,760')
    expect(await tile(/^21%.*ניצולת היום/)).toHaveAttribute('href', '/admin/utilization')
    expect(await tile(/^14%.*ניצולת השבוע/)).toHaveAttribute('href', '/admin/utilization')
    expect(screen.getAllByRole('heading', { level: 3 }).map((h) => h.textContent)).toEqual(['מגרש 1', 'מגרש 2'])
  })

  it('highlights approvals once there are some', async () => {
    renderHome('Admin', makeHome({ admin: { ...admin, pendingApprovals: 3 } }))
    expect(await tile(/^3.*הזמנות שמחכות לאישור.*מחכה לטיפול/)).toBeInTheDocument()
  })
})

describe('HomePage when the summary does not load', () => {
  it('shows only the greeting and the shortcuts while the server has no such endpoint', async () => {
    renderHome('Admin', new ApiError(404, 'Not Found'))

    expect(await screen.findByRole('heading', { level: 1, name: 'שלום, דנה' })).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText('טוען את היום שלך…')).not.toBeInTheDocument())
    const shortcuts = within(screen.getByRole('navigation', { name: 'קיצורי דרך' }))
    expect(shortcuts.getAllByRole('link').map((link) => link.getAttribute('href'))).toEqual([
      '/calendar?book=new',
      '/admin/users',
      '/admin/settings',
      '/admin/audit',
    ])
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('explains any other failure and loads again on request', async () => {
    renderHome('Player', new ApiError(500, 'boom'))
    expect(await screen.findByRole('alert')).toHaveTextContent('לא הצלחנו לטעון את הנתונים של היום.')

    summary.mockResolvedValue(makeHome({ unreadMessages: 4 }))
    await userEvent.click(screen.getByRole('button', { name: 'ניסיון נוסף' }))

    expect(await tile(/^4.*הודעות שלא נקראו/)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})

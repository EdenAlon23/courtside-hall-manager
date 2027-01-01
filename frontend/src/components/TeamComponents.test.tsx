import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import type { RosterEntry, TeamEvent } from '../models/team'
import { EventCard } from './EventCard'
import { PlayerCard } from './PlayerCard'

const player: RosterEntry = {
  playerId: 'p1',
  fullName: 'שחקן בדיקה',
  phoneE164: '+972501234567',
  email: null,
  jerseyNumber: 7,
  role: 'Captain',
  consentMessaging: false,
  consentGivenBy: null,
  hasAppAccount: true,
  guardianName: null,
  guardianPhoneE164: null,
  birthDate: null,
  otherTeams: ['מכבי'],
}

const event: TeamEvent = {
  id: 'e1',
  teamId: 't1',
  teamName: 'הפועל',
  teamColor: '#F97316',
  bookingId: null,
  type: 'Game',
  title: 'משחק ליגה',
  startUtc: '2027-01-12T18:00:00Z',
  endUtc: '2027-01-12T19:30:00Z',
  startLocal: '2027-01-12T20:00:00',
  endLocal: '2027-01-12T21:30:00',
  location: null,
  isCancelled: false,
  goingCount: 3,
  notGoingCount: 1,
  maybeCount: 0,
  rosterCount: 8,
  myRsvp: 'Maybe',
}

/** EventCard reads the hall settings (for the share links); seed them so no request is made. */
function withHall(node: ReactNode) {
  const client = new QueryClient()
  client.setQueryData(['hall-settings'], { name: 'אולם הדמו', address: 'ראשון לציון' })
  return <QueryClientProvider client={client}>{node}</QueryClientProvider>
}

const BEFORE_EVENT = Date.parse('2027-01-01T00:00:00Z')

describe('PlayerCard', () => {
  it('links to call and WhatsApp with the E.164 number and flags missing consent', () => {
    render(
      <ul>
        <PlayerCard player={player} canManage={false} onEdit={vi.fn()} onRemove={vi.fn()} />
      </ul>,
    )
    expect(screen.getByRole('link', { name: /חיוג ל/ })).toHaveAttribute('href', 'tel:+972501234567')
    expect(screen.getByRole('link', { name: /WhatsApp/ })).toHaveAttribute('href', 'https://wa.me/972501234567')
    expect(screen.getByText('050-123-4567')).toBeInTheDocument()
    expect(screen.getByText('ללא הסכמה ל-SMS')).toBeInTheDocument()
    expect(screen.getByText('גם ב: מכבי')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'עריכה' })).not.toBeInTheDocument()
    expect(screen.queryByText('פרטי הקשר מוסתרים בחשבון הדמו')).not.toBeInTheDocument()
  })

  it.each([undefined, false])('keeps the edit button when contactHidden is %s', (contactHidden) => {
    const entry = contactHidden === undefined ? player : { ...player, contactHidden }
    render(
      <ul>
        <PlayerCard player={entry} canManage onEdit={vi.fn()} onRemove={vi.fn()} />
      </ul>,
    )
    expect(screen.getByRole('button', { name: 'עריכה' })).toBeInTheDocument()
    expect(screen.getAllByRole('link')).toHaveLength(2)
  })

  it('shows a hidden number as plain text with a note, and can still remove the player', async () => {
    const hidden = { ...player, phoneE164: '+97250***4567', contactHidden: true }
    const onRemove = vi.fn()
    render(
      <ul>
        <PlayerCard player={hidden} canManage onEdit={vi.fn()} onRemove={onRemove} />
      </ul>,
    )
    expect(screen.getByText('+97250***4567')).toBeInTheDocument()
    expect(screen.getByText('פרטי הקשר מוסתרים בחשבון הדמו')).toBeInTheDocument()
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'עריכה' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'הסרה' }))
    expect(onRemove).toHaveBeenCalledWith(hidden)
  })
})

describe('EventCard', () => {
  it('lets a player answer and marks the current answer as pressed', async () => {
    const onRsvp = vi.fn()
    render(
      withHall(
        <ul>
          <EventCard event={event} now={BEFORE_EVENT} canManage={false} onRsvp={onRsvp} />
        </ul>,
      ),
    )
    expect(screen.getByRole('button', { name: 'אולי' })).toHaveAttribute('aria-pressed', 'true')
    await userEvent.click(screen.getByRole('button', { name: 'מגיע/ה' }))
    expect(onRsvp).toHaveBeenCalledWith(event, 'Going')
  })

  it('shows the coach counts including players who have not answered', () => {
    render(
      withHall(
        <ul>
          <EventCard event={event} now={BEFORE_EVENT} canManage />
        </ul>,
      ),
    )
    // The counts are part of the button's name, not hidden by it. A zero for "maybe" would only be noise.
    expect(screen.getByRole('button', { name: /מי מגיע:.*3 מגיעים.*1 לא.*4 לא ענו/ })).toBeInTheDocument()
    expect(screen.queryByText('0 אולי')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'תזכורת למי שלא ענה' })).toBeInTheDocument()
  })

  it('hides RSVP buttons once the event started', () => {
    render(
      withHall(
        <ul>
          <EventCard event={event} now={Date.parse('2027-01-13T00:00:00Z')} canManage={false} />
        </ul>,
      ),
    )
    expect(screen.queryByRole('button', { name: 'מגיע/ה' })).not.toBeInTheDocument()
    expect(screen.getByText('אולי')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'שיתוף ויומן' })).not.toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'הוספה ליומן ושיתוף' })).not.toBeInTheDocument()
  })

  it('offers Google Calendar and WhatsApp links with the hall address for an upcoming event, behind one button', async () => {
    render(
      withHall(
        <ul>
          <EventCard event={event} now={BEFORE_EVENT} canManage={false} />
        </ul>,
      ),
    )
    const share = screen.getByRole('button', { name: 'שיתוף ויומן' })
    expect(share).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('link', { name: /ליומן Google/ })).not.toBeInTheDocument()

    share.focus()
    await userEvent.keyboard('{Enter}')
    expect(share).toHaveAttribute('aria-expanded', 'true')

    const calendar = new URL(screen.getByRole('link', { name: /ליומן Google/ }).getAttribute('href')!)
    expect(calendar.searchParams.get('location')).toContain('ראשון לציון')
    const whatsApp = screen.getByRole('link', { name: /שיתוף בוואטסאפ/ })
    expect(whatsApp).toHaveAttribute('target', '_blank')
    expect(decodeURIComponent(whatsApp.getAttribute('href')!)).toContain('google.com/maps')
  })
})

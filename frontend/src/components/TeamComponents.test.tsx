import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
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

const BEFORE_EVENT = Date.parse('2027-01-01T00:00:00Z')

describe('PlayerCard', () => {
  it('links to call and WhatsApp with the E.164 number and flags missing consent', () => {
    render(
      <ul>
        <PlayerCard player={player} canManage={false} onEdit={vi.fn()} onRemove={vi.fn()} />
      </ul>,
    )
    expect(screen.getByRole('link', { name: /התקשרות/ })).toHaveAttribute('href', 'tel:+972501234567')
    expect(screen.getByRole('link', { name: /WhatsApp/ })).toHaveAttribute('href', 'https://wa.me/972501234567')
    expect(screen.getByText('050-123-4567')).toBeInTheDocument()
    expect(screen.getByText('ללא הסכמה ל-SMS')).toBeInTheDocument()
    expect(screen.getByText('גם ב: מכבי')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'עריכה' })).not.toBeInTheDocument()
  })
})

describe('EventCard', () => {
  it('lets a player answer and marks the current answer as pressed', async () => {
    const onRsvp = vi.fn()
    render(
      <ul>
        <EventCard event={event} now={BEFORE_EVENT} canManage={false} onRsvp={onRsvp} />
      </ul>,
    )
    expect(screen.getByRole('button', { name: 'אולי' })).toHaveAttribute('aria-pressed', 'true')
    await userEvent.click(screen.getByRole('button', { name: 'מגיע/ה' }))
    expect(onRsvp).toHaveBeenCalledWith(event, 'Going')
  })

  it('shows the coach counts including players who have not answered', () => {
    render(
      <ul>
        <EventCard event={event} now={BEFORE_EVENT} canManage />
      </ul>,
    )
    expect(screen.getByText('4 לא ענו')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'תזכורת למי שלא ענה' })).toBeInTheDocument()
  })

  it('hides RSVP buttons once the event started', () => {
    render(
      <ul>
        <EventCard event={event} now={Date.parse('2027-01-13T00:00:00Z')} canManage={false} />
      </ul>,
    )
    expect(screen.queryByRole('button', { name: 'מגיע/ה' })).not.toBeInTheDocument()
    expect(screen.getByText('אולי')).toBeInTheDocument()
  })
})

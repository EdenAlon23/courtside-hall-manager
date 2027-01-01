import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useSlotSelection } from '../hooks/useSlotSelection'
import type { Booking, CourtAvailability } from '../models/booking'
import { makeBooking } from '../test/fixtures'
import { CourtColumn } from './CourtColumn'

const slot = (hour: number, isAvailable: boolean, halfA = isAvailable) => ({
  startLocal: `2099-01-06T${hour}:00:00`,
  endLocal: `2099-01-06T${hour + 1}:00:00`,
  isAvailable,
  halfAAvailable: halfA,
  halfBAvailable: isAvailable,
})

const court: CourtAvailability = {
  courtId: 'c1',
  courtName: 'מגרש 1',
  allowsHalfBooking: true,
  slots: [slot(18, true), slot(19, false, true), slot(20, false), slot(21, false), slot(22, false)],
}

interface ColumnProps {
  court?: CourtAvailability
  bookings?: Booking[]
  minMinutes?: number
  isPlayer?: boolean
}

function Column({ court: shown = court, bookings = [], minMinutes = 60, isPlayer = false }: ColumnProps) {
  const picker = useSlotSelection('2099-01-06', { date: '2099-01-06', slotMinutes: 60, minBookingMinutes: minMinutes, courts: [shown] })
  return <CourtColumn court={shown} bookings={bookings} hiddenOnMobile={false} scrollToTime="16:00" isPlayer={isPlayer} picker={picker} />
}

describe('CourtColumn', () => {
  it('lets anyone mark a free hour or half, and marks it in words and a pressed state', async () => {
    render(<Column bookings={[makeBooking()]} />)
    const full = screen.getByRole('button', { name: /^18:00.*פנוי/ })
    await userEvent.click(full)
    expect(full).toHaveAttribute('aria-pressed', 'true')
    expect(full).toHaveTextContent('נבחר')

    // Only half A is free at 19:00, so the whole-court selection cannot grow into it.
    const half = screen.getByRole('button', { name: /^½ פנוי.*חצי א'.*19:00/ })
    await userEvent.click(half)
    expect(half).toHaveAttribute('aria-pressed', 'true')
    expect(full).toHaveAttribute('aria-pressed', 'false')
    expect(screen.getAllByText('הפועל נוער')).toHaveLength(1)
    expect(screen.getByText(/20:00–22:00/)).toBeInTheDocument()
  })

  it('can be scrolled with the keyboard when nothing in it can take focus', () => {
    render(<Column court={{ ...court, slots: [slot(20, false), slot(21, false)] }} />)
    expect(screen.getByRole('group', { name: 'שעות היום: מגרש 1' })).toHaveAttribute('tabindex', '0')
    // 20:00-22:00 is one row.
    expect(screen.getAllByText(/לא זמין/)).toHaveLength(1)
  })

  it('does not select an hour that is too short to start a booking', async () => {
    render(<Column minMinutes={120} />)
    const late = screen.getByRole('button', { name: /^½ פנוי · קצר מדי להתחלה/ })
    expect(late).toHaveAttribute('aria-disabled', 'true')
    await userEvent.click(late)
    expect(late).toHaveAttribute('aria-pressed', 'false')
  })

  it("names a player's own booking", () => {
    render(<Column bookings={[makeBooking({ teamId: null, teamName: null })]} isPlayer />)
    expect(screen.getByText('ההזמנה שלי')).toBeInTheDocument()
  })

  it('says the half and the time of every half cell: booked, continued and taken', () => {
    const booking = makeBooking({ area: 'HalfA', startLocal: '2099-01-06T19:00:00', endLocal: '2099-01-06T21:00:00' })
    const halves = { ...court, slots: [slot(19, false), slot(20, false)] }
    render(<Column court={halves} bookings={[booking]} />)
    const [first, second] = screen.getAllByRole('listitem')
    expect(first).toHaveTextContent(/½ הפועל נוער.*חצי א'.*19:00.*½ תפוס.*חצי ב'.*19:00/)
    expect(second).toHaveTextContent(/הפועל נוער \(המשך\).*חצי א'.*20:00.*½ תפוס.*חצי ב'.*20:00/)
  })
})

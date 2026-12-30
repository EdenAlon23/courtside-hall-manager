import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { CourtAvailability } from '../models/booking'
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

describe('CourtColumn', () => {
  it('shows free slots as plain text to someone who cannot book', () => {
    render(<CourtColumn court={court} bookings={[]} hiddenOnMobile={false} scrollToTime="16:00" />)
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(screen.getByText('פנוי')).toBeInTheDocument()
    expect(screen.getByText('½ פנוי')).toBeInTheDocument()
    // Nothing inside can take focus, so the scrolling list itself must, or the keyboard could not scroll it.
    expect(screen.getByRole('group', { name: 'שעות היום: מגרש 1' })).toHaveAttribute('tabindex', '0')
    // 20:00-23:00 is one row.
    expect(screen.getAllByText(/לא זמין/)).toHaveLength(1)
  })

  it('lets a coach book a free slot or half, and shows a booking once with its team and hours', async () => {
    const onPick = vi.fn()
    render(<CourtColumn court={court} bookings={[makeBooking()]} hiddenOnMobile={false} scrollToTime="16:00" onPick={onPick} />)
    await userEvent.click(screen.getByRole('button', { name: /18:00.*פנוי · להזמנה/ }))
    await userEvent.click(screen.getByRole('button', { name: /^½ פנוי · להזמנה.*חצי א'.*19:00/ }))
    expect(onPick.mock.calls).toEqual([['18:00'], ['19:00', 'HalfA']])
    expect(screen.getAllByText('הפועל נוער')).toHaveLength(1)
    expect(screen.getByText(/20:00–22:00/)).toBeInTheDocument()
  })

  it('says the half and the time of every half cell: booked, continued and taken', () => {
    const booking = makeBooking({ area: 'HalfA', startLocal: '2099-01-06T19:00:00', endLocal: '2099-01-06T21:00:00' })
    const halves = { ...court, slots: [slot(19, false), slot(20, false)] }
    render(<CourtColumn court={halves} bookings={[booking]} hiddenOnMobile={false} scrollToTime="16:00" onPick={vi.fn()} />)
    const [first, second] = screen.getAllByRole('listitem')
    expect(first).toHaveTextContent(/½ הפועל נוער.*חצי א'.*19:00.*½ תפוס.*חצי ב'.*19:00/)
    expect(second).toHaveTextContent(/הפועל נוער \(המשך\).*חצי א'.*20:00.*½ תפוס.*חצי ב'.*20:00/)
  })
})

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
    // 20:00-23:00 is one row.
    expect(screen.getAllByText(/לא זמין/)).toHaveLength(1)
  })

  it('lets a coach book a free slot or half, and shows a booking once with its team and hours', async () => {
    const onPick = vi.fn()
    render(<CourtColumn court={court} bookings={[makeBooking()]} hiddenOnMobile={false} scrollToTime="16:00" onPick={onPick} />)
    await userEvent.click(screen.getByRole('button', { name: /18:00.*פנוי · להזמנה/ }))
    await userEvent.click(screen.getByRole('button', { name: '½ פנוי · להזמנה' }))
    expect(onPick.mock.calls).toEqual([['18:00'], ['19:00', 'HalfA']])
    expect(screen.getAllByText('הפועל נוער')).toHaveLength(1)
    expect(screen.getByText(/20:00–22:00/)).toBeInTheDocument()
  })
})

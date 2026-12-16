import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { Court } from '../models/court'
import { ApiError } from '../services/apiClient'
import { BookingFormDialog } from './BookingFormDialog'

const courts: Court[] = [
  {
    id: 'c1',
    name: 'מגרש 1',
    description: null,
    hourlyRate: 180,
    peakHourlyRate: 220,
    isActive: true,
    sortOrder: 1,
    allowsHalfBooking: true,
  },
  {
    id: 'c2',
    name: 'מגרש 2',
    description: null,
    hourlyRate: 180,
    peakHourlyRate: 220,
    isActive: true,
    sortOrder: 2,
    allowsHalfBooking: false,
  },
]

const conflict = new ApiError(
  409,
  'taken',
  't1',
  {},
  {
    type: 'https://courtside-hall-manager.vercel.app/problems/booking-conflict',
    alternatives: [
      { courtId: 'c1', courtName: 'מגרש 1', startLocal: '2027-01-12T20:00:00', endLocal: '2027-01-12T22:00:00', area: 'HalfB' },
    ],
  },
)

function renderDialog(error: unknown, onSubmit = vi.fn()) {
  render(
    <BookingFormDialog
      draft={{ courtId: 'c1', date: '2027-01-12', startTime: '20:00' }}
      courts={courts}
      teams={[]}
      startTimes={['19:00', '20:00', '21:00']}
      durations={[60, 90, 120]}
      isSaving={false}
      error={error}
      onSubmit={onSubmit}
      onClose={vi.fn()}
    />,
  )
  return onSubmit
}

describe('BookingFormDialog', () => {
  it('submits the hall-local start time and duration', async () => {
    const onSubmit = renderDialog(null)

    await userEvent.click(screen.getByRole('button', { name: 'הזמנה' }))

    expect(onSubmit).toHaveBeenCalledWith({
      courtId: 'c1',
      teamId: null,
      startLocal: '2027-01-12T20:00',
      durationMinutes: 120,
      notes: null,
      createTeamEvent: false,
      area: 'Full',
    })
  })

  it('books the right half when it is tapped on the court picture', async () => {
    const onSubmit = renderDialog(null)

    await userEvent.click(screen.getAllByRole('button', { name: "חצי א' (ימין)" })[0]!)
    await userEvent.click(screen.getByRole('button', { name: 'הזמנה' }))

    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ courtId: 'c1', area: 'HalfA' }))
  })

  it('offers the server alternatives after a 409 and books the one picked', async () => {
    const onSubmit = renderDialog(conflict)

    expect(screen.getByText('המגרש תפוס בשעות שנבחרו.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /מגרש 1 · חצי ב' \(שמאל\) · \u206620:00–22:00/ }))

    expect(onSubmit).toHaveBeenCalledWith(
      expect.objectContaining({ courtId: 'c1', area: 'HalfB', startLocal: '2027-01-12T20:00', durationMinutes: 120 }),
    )
  })
})

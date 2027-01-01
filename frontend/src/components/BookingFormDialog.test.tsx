import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { Court } from '../models/court'
import type { BookingPreview } from '../models/ai'
import type { TeamSummary } from '../models/booking'
import { ApiError } from '../services/apiClient'
import { bookingService } from '../services/bookingService'
import { TestProviders } from '../test/TestProviders'
import { authValue, userWith } from '../test/fixtures'
import { BookingFormDialog } from './BookingFormDialog'

vi.mock('../services/bookingService', () => ({ bookingService: { availability: vi.fn(), preview: vi.fn() } }))
const preview = vi.mocked(bookingService.preview)

const priced = (overrides: Partial<BookingPreview> = {}): BookingPreview => ({
  courtId: 'c1',
  courtName: 'מגרש 1',
  area: 'Full',
  teamId: null,
  teamName: null,
  startLocal: '2027-01-12T20:00:00',
  endLocal: '2027-01-12T22:00:00',
  durationMinutes: 120,
  price: 440,
  initialStatus: 'Confirmed',
  isAvailable: true,
  alternatives: [],
  ...overrides,
})

beforeEach(() => {
  preview.mockResolvedValue(priced())
  vi.mocked(bookingService.availability).mockResolvedValue({ date: '2027-01-12', slotMinutes: 30, minBookingMinutes: 60, courts: [] })
})
afterEach(() => vi.resetAllMocks())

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

function renderDialog(error: unknown, teams: TeamSummary[] | null = [], isSaving = false) {
  const onSubmit = vi.fn()
  render(
    <TestProviders auth={authValue(userWith('Player'))}>
    <BookingFormDialog
      draft={{ courtId: 'c1', date: '2027-01-12', startTime: '20:00' }}
      courts={courts}
      teams={teams}
      startTimes={['19:00', '20:00', '21:00']}
      durations={[60, 90, 120]}
      isSaving={isSaving}
      error={error}
      onSubmit={onSubmit}
      onClose={vi.fn()}
    />
    </TestProviders>,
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

  it('shows the price of the current values and asks again only when they change, not while typing notes', async () => {
    renderDialog(null)
    expect(await screen.findByText(/^מחיר:.*440/)).toBeInTheDocument()

    preview.mockResolvedValue(priced({ price: 220, initialStatus: 'Pending' }))
    await userEvent.selectOptions(screen.getByLabelText('משך'), '60')
    expect(await screen.findByText(/^מחיר:.*220/)).toBeInTheDocument()
    expect(screen.getByText(/עד אישור מנהל האולם/)).toBeInTheDocument()
    expect(preview).toHaveBeenLastCalledWith(expect.objectContaining({ startLocal: '2027-01-12T20:00', durationMinutes: 60, teamId: null, notes: null }))

    await userEvent.type(screen.getByLabelText('הערות'), 'כדורים')
    expect(preview).toHaveBeenCalledTimes(2)
  })

  it('books also when the price does not load', async () => {
    preview.mockRejectedValue(new ApiError(500, 'boom'))
    const onSubmit = renderDialog(null)
    await waitFor(() => expect(preview).toHaveBeenCalled())
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'הזמנה' }))
    expect(onSubmit).toHaveBeenCalledOnce()
  })

  it('says when the time is already taken', async () => {
    preview.mockResolvedValue(priced({ isAvailable: false }))
    renderDialog(null)
    expect(await screen.findByText('המגרש תפוס בזמן הזה.')).toBeInTheDocument()
  })

  it('does not call the hours taken while they are being saved', async () => {
    preview.mockResolvedValue(priced({ isAvailable: false }))
    renderDialog(null, null, true)
    expect(await screen.findByText(/^מחיר:/)).toBeInTheDocument()
    expect(screen.queryByText('המגרש תפוס בזמן הזה.')).not.toBeInTheDocument()
  })

  it('has no team field for a player', () => {
    renderDialog(null, null)
    expect(screen.queryByLabelText('קבוצה')).not.toBeInTheDocument()
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })
})

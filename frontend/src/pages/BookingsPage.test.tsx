import { QueryClient } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { UserRole } from '../models/auth'
import type { AvailabilitySlot, Booking } from '../models/booking'
import type { HallSettings } from '../models/court'
import { ApiError } from '../services/apiClient'
import { bookingService } from '../services/bookingService'
import { courtService } from '../services/courtService'
import { TestProviders } from '../test/TestProviders'
import { authValue, hallSettings, makeBooking, makeCourt, userWith } from '../test/fixtures'
import { addDays, todayInHall } from '../utils/hallTime'
import { BookingsPage } from './BookingsPage'

// `move-booking.md`: the "move" button and dialog, and a success notice after every action on this page.

vi.mock('../services/bookingService', () => ({
  bookingService: { list: vi.fn(), availability: vi.fn(), move: vi.fn(), cancel: vi.fn(), approve: vi.fn(), reject: vi.fn(), recordPayment: vi.fn() },
}))
vi.mock('../services/courtService', () => ({ courtService: { list: vi.fn(), getSettings: vi.fn() } }))

const service = vi.mocked(bookingService)
const day = addDays(todayInHall(), 5)
const nextDay = addDays(day, 1)

const onDay = (overrides: Partial<Booking> = {}) =>
  makeBooking({
    startLocal: `${day}T20:00:00`,
    endLocal: `${day}T22:00:00`,
    startUtc: `${day}T18:00:00Z`,
    endUtc: `${day}T20:00:00Z`,
    ...overrides,
  })

/** One-hour slots from 18:00 to 23:00; the listed start hours are booked. */
const slots = (date: string, booked: number[], canSplit = true): AvailabilitySlot[] =>
  [18, 19, 20, 21, 22].map((hour) => {
    const isFree = !booked.includes(hour)
    // The server never offers half of a court that cannot be split.
    return {
      startLocal: `${date}T${hour}:00:00`,
      endLocal: `${date}T${hour + 1}:00:00`,
      isAvailable: isFree,
      halfAAvailable: isFree && canSplit,
      halfBAvailable: isFree && canSplit,
      halfABooked: !isFree,
      halfBBooked: !isFree,
    }
  })

function renderPage(role: UserRole, bookings: Booking[], settings: Partial<HallSettings> = {}) {
  service.list.mockResolvedValue(bookings)
  service.availability.mockImplementation((date) =>
    Promise.resolve({
      date,
      slotMinutes: 60,
      minBookingMinutes: 60,
      // On the booking's own day it takes 20-22 and someone else takes 18.
      courts: [
        { courtId: 'c1', courtName: 'מגרש 1', allowsHalfBooking: true, slots: slots(date, date === day ? [18, 20, 21] : []) },
        { courtId: 'c2', courtName: 'מגרש 2', allowsHalfBooking: false, slots: slots(date, [22], false) },
      ],
    }),
  )
  vi.mocked(courtService.list).mockResolvedValue([makeCourt(), makeCourt({ id: 'c2', name: 'מגרש 2', allowsHalfBooking: false })])
  vi.mocked(courtService.getSettings).mockResolvedValue({ ...hallSettings, ...settings })
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  const invalidate = vi.spyOn(client, 'invalidateQueries')
  render(
    <TestProviders auth={authValue(userWith(role))} client={client} path="/bookings">
      <BookingsPage />
    </TestProviders>,
  )
  return { invalidatedRoots: () => invalidate.mock.calls.map(([filters]) => filters?.queryKey?.[0]) }
}

async function openMove() {
  await userEvent.click(await screen.findByRole('button', { name: 'שינוי מועד' }))
  return within(await screen.findByRole('dialog', { name: 'שינוי מועד' }))
}

/** The success banner; the page has other live regions. */
const notice = async (text: RegExp) => (await screen.findByText(text)).closest('[role="status"]')

afterEach(() => vi.resetAllMocks())

describe('for a player', () => {
  it('shows everything ahead under "my bookings", with a way to book, cancel and move', async () => {
    const far = addDays(todayInHall(), 200)
    renderPage('Player', [onDay({ startLocal: `${far}T20:00:00`, endLocal: `${far}T22:00:00`, startUtc: `${far}T18:00:00Z`, teamId: null, teamName: null })])
    expect(screen.getByRole('heading', { level: 1, name: 'ההזמנות שלי' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'הזמנת מגרש' })).toHaveAttribute('href', '/calendar?book=new')
    expect(await screen.findByRole('button', { name: 'שינוי מועד' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'ביטול' })).toBeInTheDocument()
    // The server refuses more than 62 days in one request.
    for (const [from, to] of service.list.mock.calls) expect(Date.parse(to) - Date.parse(from)).toBeLessThanOrEqual(62 * 86_400_000)
  })
})

describe("another person's booking in a demo account", () => {
  it("shows the server's reason for a refusal as it is", async () => {
    const title = 'חשבון הדמו לא יכול לשנות הזמנות של אנשים אחרים.'
    service.cancel.mockRejectedValue(new ApiError(403, title, undefined, {}, { title }))
    service.approve.mockRejectedValue(new ApiError(403, title, undefined, {}, { title }))
    renderPage('Admin', [onDay({ status: 'Pending' })])
    await userEvent.click(await screen.findByRole('button', { name: 'אישור' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(title)
    await userEvent.click(screen.getByRole('button', { name: 'ביטול' }))
    const dialog = within(screen.getByRole('dialog'))
    await userEvent.click(dialog.getByRole('button', { name: 'ביטול ההזמנה' }))
    expect(await dialog.findByRole('alert')).toHaveTextContent(title)
  })
})

describe('moving a booking', () => {
  it('offers up to 8 hours, like a new booking', async () => {
    renderPage('Player', [onDay()])
    const dialog = await openMove()
    expect(within(dialog.getByLabelText('משך')).getAllByRole('option').at(-1)).toHaveValue('480')
  })

  it('is offered only for an active booking that has not started and that the caller may edit', async () => {
    renderPage('Coach', [
      onDay({ id: 'started', startUtc: '2020-01-01T10:00:00Z' }),
      onDay({ id: 'done', status: 'Completed' }),
      onDay({ id: 'other', canEdit: false }),
      onDay({ id: 'pending', status: 'Pending' }),
      onDay({ id: 'confirmed' }),
    ])
    expect(await screen.findAllByRole('button', { name: 'שינוי מועד' })).toHaveLength(2)
  })

  it('opens with the current values and counts its own slot as free', async () => {
    renderPage('Coach', [onDay()])
    const dialog = await openMove()

    expect(dialog.getByLabelText('מגרש')).toHaveValue('c1')
    expect(dialog.getByLabelText('תאריך')).toHaveValue(day)
    expect(dialog.getByLabelText('שעת התחלה')).toHaveValue('20:00')
    expect(dialog.getByLabelText('משך')).toHaveValue('120')
    expect(dialog.getByRole('radio', { name: 'מגרש מלא' })).toBeChecked()

    const start = within(dialog.getByLabelText('שעת התחלה'))
    // 18:00 is someone else's; 19:00-21:00 only touches this booking.
    expect(await start.findByRole('option', { name: '18:00 · תפוס' })).toBeInTheDocument()
    expect(start.getByRole('option', { name: '19:00' })).toBeInTheDocument()
    expect(start.getByRole('option', { name: '20:00' })).toBeInTheDocument()
    expect(dialog.getByRole('radio', { name: 'מגרש מלא' })).toBeEnabled()
  })

  it('marks only the taken times of a court that cannot be split', async () => {
    renderPage('Coach', [onDay({ endLocal: `${day}T21:00:00` })])
    const dialog = await openMove()
    await userEvent.selectOptions(dialog.getByLabelText('מגרש'), 'c2')
    await waitFor(() =>
      expect(within(dialog.getByLabelText('שעת התחלה')).getAllByRole('option').map((o) => o.textContent)).toEqual([
        '18:00',
        '19:00',
        '20:00',
        '21:00',
        '22:00 · תפוס',
      ]),
    )
  })

  it('keeps the length of a booking longer than the usual choices', async () => {
    const long = onDay({ startLocal: `${day}T18:00:00`, endLocal: `${day}T23:00:00` })
    renderPage('Coach', [long])
    service.move.mockResolvedValue(long)
    const dialog = await openMove()
    expect(dialog.getByLabelText('משך')).toHaveValue('300')
    await userEvent.click(dialog.getByRole('button', { name: 'שמירת המועד החדש' }))
    await waitFor(() => expect(service.move).toHaveBeenCalledWith('b1', expect.objectContaining({ durationMinutes: 300 })))
  })

  it('says beforehand that the practice moves and players will be asked again', async () => {
    renderPage('Coach', [onDay()])
    const dialog = await openMove()
    expect(dialog.getByText(/האימון של הקבוצה יעבור יחד עם ההזמנה.*יתבקשו לענות שוב/)).toBeInTheDocument()
    expect(dialog.queryByText(/תחכה שוב לאישור/)).not.toBeInTheDocument()
  })

  it('warns a coach that a confirmed booking goes back to waiting when the hall requires approval', async () => {
    renderPage('Coach', [onDay()], { requiresApproval: true })
    expect((await openMove()).getByText(/תחכה שוב לאישור/)).toBeInTheDocument()
  })

  it('sends the new time with the stored notes, then confirms date, time, court and price and refreshes everything', async () => {
    const { invalidatedRoots } = renderPage('Coach', [onDay()])
    service.move.mockResolvedValue(
      onDay({ courtId: 'c2', courtName: 'מגרש 2', startLocal: `${nextDay}T19:00:00`, endLocal: `${nextDay}T20:00:00`, price: 180 }),
    )
    const dialog = await openMove()

    await userEvent.selectOptions(dialog.getByLabelText('מגרש'), 'c2')
    await userEvent.clear(dialog.getByLabelText('תאריך'))
    await userEvent.type(dialog.getByLabelText('תאריך'), nextDay)
    await userEvent.selectOptions(dialog.getByLabelText('שעת התחלה'), '19:00')
    await userEvent.selectOptions(dialog.getByLabelText('משך'), '60')
    await userEvent.click(dialog.getByRole('button', { name: 'שמירת המועד החדש' }))

    expect(await notice(/ההזמנה הועברה: מגרש 2, .*19:00–20:00.*180/)).toBeInTheDocument()
    expect(service.move).toHaveBeenCalledExactlyOnceWith('b1', {
      courtId: 'c2',
      startLocal: `${nextDay}T19:00`,
      durationMinutes: 60,
      notes: 'להביא כדורים',
      area: 'Full',
    })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(invalidatedRoots()).toEqual(expect.arrayContaining(['bookings', 'events', 'home']))
  })

  it('says so when the moved booking waits for approval again', async () => {
    renderPage('Coach', [onDay()], { requiresApproval: true })
    service.move.mockResolvedValue(onDay({ status: 'Pending' }))
    await userEvent.click((await openMove()).getByRole('button', { name: 'שמירת המועד החדש' }))
    expect(await notice(/ההזמנה הועברה.*מחכה לאישור מנהל האולם/)).toBeInTheDocument()
  })

  it('offers the free alternatives after a conflict and moves to the one picked', async () => {
    renderPage('Coach', [onDay()])
    service.move.mockRejectedValueOnce(
      new ApiError(409, 'taken', undefined, {}, {
        type: 'https://example.com/problems/booking-conflict',
        alternatives: [
          { courtId: 'c1', courtName: 'מגרש 1', startLocal: `${nextDay}T21:00:00`, endLocal: `${nextDay}T22:00:00`, area: 'HalfB' },
        ],
      }),
    )
    // Still saving while the test looks: the dialog stays open.
    service.move.mockReturnValueOnce(new Promise(() => undefined))
    const dialog = await openMove()
    await userEvent.click(dialog.getByRole('button', { name: 'שמירת המועד החדש' }))
    await userEvent.click(await dialog.findByRole('button', { name: /מגרש 1 · חצי ב'.*21:00–22:00/ }))
    // The alternatives disappear when one is picked; focus waits on the submit button instead of being lost.
    expect(dialog.getByRole('button', { name: 'שמירת המועד החדש' })).toHaveFocus()

    await waitFor(() => expect(service.move).toHaveBeenCalledTimes(2))
    expect(service.move).toHaveBeenLastCalledWith('b1', {
      courtId: 'c1',
      startLocal: `${nextDay}T21:00`,
      durationMinutes: 60,
      notes: 'להביא כדורים',
      area: 'HalfB',
    })
  })

  it('shows the reason the server gives when it is too close to the start, or a hall rule is broken', async () => {
    renderPage('Coach', [onDay()])
    const tooClose = 'קרוב מדי להתחלה'
    service.move.mockRejectedValueOnce(new ApiError(409, tooClose, undefined, {}, { title: tooClose }))
    service.move.mockRejectedValueOnce(new ApiError(400, 'invalid', undefined, { startLocal: ['ההזמנה חייבת להסתיים עד 23:00'] }))
    const dialog = await openMove()

    await userEvent.click(dialog.getByRole('button', { name: 'שמירת המועד החדש' }))
    expect(await dialog.findByText(tooClose)).toBeInTheDocument()
    await userEvent.click(dialog.getByRole('button', { name: 'שמירת המועד החדש' }))
    expect(await dialog.findByText('ההזמנה חייבת להסתיים עד 23:00')).toBeInTheDocument()
  })
})

describe('other actions confirm what happened', () => {
  it('approves the version that was on the screen, and keeps focus on the card', async () => {
    renderPage('Admin', [onDay({ status: 'Pending', version: 7 })])
    service.approve.mockResolvedValue(onDay())
    const button = await screen.findByRole('button', { name: 'אישור' })
    service.list.mockResolvedValue([onDay({ version: 8 })])
    await userEvent.click(button)
    expect(await notice(/ההזמנה אושרה: מגרש 1/)).toBeInTheDocument()
    expect(service.approve).toHaveBeenCalledExactlyOnceWith('b1', 7)
    expect(screen.queryByRole('button', { name: 'אישור' })).not.toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('button', { name: 'שינוי מועד' }).closest('li')).toHaveFocus())
  })

  it('explains that the booking changed since it was opened, and loads the list again', async () => {
    renderPage('Admin', [onDay({ status: 'Pending', version: 7 })])
    const changed = 'ההזמנה השתנתה מאז שפתחתם אותה. בדקו אותה שוב.'
    service.approve.mockRejectedValue(new ApiError(409, changed, undefined, {}, { title: changed }))
    const button = await screen.findByRole('button', { name: 'אישור' })
    service.list.mockResolvedValue([onDay({ status: 'Pending', version: 8, courtName: 'מגרש 9' })])
    await userEvent.click(button)
    expect(await screen.findByRole('alert')).toHaveTextContent(changed)
    expect(await screen.findByText(/מגרש 9/)).toBeInTheDocument()
  })

  it('explains why a request with payments cannot be rejected', async () => {
    renderPage('Admin', [onDay({ status: 'Pending', paidAmount: 100 })])
    const paid = 'להזמנה הזו יש תשלומים.'
    service.reject.mockRejectedValue(new ApiError(409, paid, undefined, {}, { title: paid }))
    await userEvent.click(await screen.findByRole('button', { name: 'דחייה' }))
    const dialog = within(await screen.findByRole('dialog'))
    await userEvent.click(dialog.getByRole('button', { name: 'דחייה' }))
    expect(await dialog.findByRole('alert')).toHaveTextContent(paid)
  })

  it('rejects', async () => {
    renderPage('Admin', [onDay({ status: 'Pending' })])
    service.reject.mockResolvedValue(onDay({ status: 'Cancelled' }))
    await userEvent.click(await screen.findByRole('button', { name: 'דחייה' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'דחייה' }))
    expect(await notice(/הבקשה נדחתה: מגרש 1/)).toBeInTheDocument()
  })

  it('cancels, and says when payment is still due', async () => {
    renderPage('Coach', [onDay()])
    service.cancel.mockResolvedValue(onDay({ status: 'Cancelled', isLateCancellation: true }))
    await userEvent.click(await screen.findByRole('button', { name: 'ביטול' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'ביטול ההזמנה' }))
    expect(await notice(/ההזמנה בוטלה.*ביטול מאוחר/)).toBeInTheDocument()
  })

  it('records a payment', async () => {
    renderPage('Admin', [onDay()])
    service.recordPayment.mockResolvedValue({ id: 'p1', bookingId: 'b1', amount: 440, method: 'Bit', paidAt: '2027-01-01T00:00:00Z', reference: null })
    await userEvent.click(await screen.findByRole('button', { name: 'רישום תשלום' }))
    await userEvent.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'רישום תשלום' }))
    expect(await notice(/נרשם תשלום של .*440.*מגרש 1/)).toBeInTheDocument()
  })
})

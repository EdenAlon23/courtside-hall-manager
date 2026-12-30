import type { AvailabilitySlot } from '../models/booking'
import { makeBooking } from '../test/fixtures'
import { buildCalendarRows, rowIndexAt } from './calendarRows'

const at = (hour: number) => `2027-01-05T${String(hour).padStart(2, '0')}:00:00`

const slot = (hour: number, state: 'free' | 'closed' | 'halfA' = 'free'): AvailabilitySlot => ({
  startLocal: at(hour),
  endLocal: at(hour + 1),
  isAvailable: state === 'free',
  halfAAvailable: state !== 'closed',
  halfBAvailable: state === 'free',
})

/** "kind start-end", enough to read a whole day at a glance. */
const outline = (rows: ReturnType<typeof buildCalendarRows>) =>
  rows.map((r) => `${r.kind}${r.kind === 'closed' && r.isPast ? ' past' : ''} ${Number(r.startLocal.slice(11, 13))}-${Number(r.endLocal.slice(11, 13))}`)

describe('buildCalendarRows', () => {
  it('merges past slots into one row, and keeps later closed slots apart from them', () => {
    const slots = [slot(7, 'closed'), slot(8, 'closed'), slot(9, 'closed'), slot(10, 'closed'), slot(11), slot(12, 'closed')]
    expect(outline(buildCalendarRows(slots, [], at(8)))).toEqual(['closed past 7-9', 'closed 9-11', 'slot 11-12', 'closed 12-13'])
  })

  it('never merges free slots: each is its own start time', () => {
    expect(outline(buildCalendarRows([slot(7), slot(8)], [], at(6)))).toEqual(['slot 7-8', 'slot 8-9'])
  })

  it('does not merge across a gap in the day', () => {
    expect(outline(buildCalendarRows([slot(7, 'closed'), slot(9, 'closed')], [], at(0)))).toEqual(['closed 7-8', 'closed 9-10'])
  })

  it('shows a whole-court booking once over all its slots, and two in a row as two', () => {
    const first = makeBooking({ id: 'a', startLocal: at(8), endLocal: at(10) })
    const second = makeBooking({ id: 'b', startLocal: at(10), endLocal: at(11) })
    const rows = buildCalendarRows([slot(7), slot(8, 'closed'), slot(9, 'closed'), slot(10, 'closed')], [first, second], at(0))
    expect(outline(rows)).toEqual(['slot 7-8', 'booking 8-10', 'booking 10-11'])
    expect(rows[1]).toMatchObject({ slotCount: 2, booking: { id: 'a' } })
  })

  it('leaves half-court slots one by one, with the bookings on them', () => {
    const half = makeBooking({ area: 'HalfB', startLocal: at(8), endLocal: at(10) })
    const rows = buildCalendarRows([slot(8, 'halfA'), slot(9, 'halfA')], [half], at(0))
    expect(outline(rows)).toEqual(['slot 8-9', 'slot 9-10'])
    expect(rows[1]).toMatchObject({ bookings: [{ id: 'b1' }] })
  })
})

describe('rowIndexAt', () => {
  const rows = buildCalendarRows([slot(14, 'closed'), slot(15, 'closed'), slot(16, 'closed'), slot(17)], [], at(23))

  it('finds the merged row that contains the time, not only one that starts at it', () => {
    expect(rowIndexAt(rows, '16:00')).toBe(0)
    expect(rowIndexAt(rows, '17:00')).toBe(1)
  })

  it('has no row before the hall opens', () => {
    expect(rowIndexAt(rows, '09:00')).toBe(-1)
  })
})

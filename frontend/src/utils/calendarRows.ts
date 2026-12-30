import type { AvailabilitySlot, Booking, LocalDateTime } from '../models/booking'

/** One row of a court's day column. Every row knows the slots it covers, so the column can still scroll to a time. */
export type CalendarRow =
  /** Consecutive slots nobody can book: already over, or closed/taken without details. */
  | { kind: 'closed'; startLocal: LocalDateTime; endLocal: LocalDateTime; isPast: boolean }
  /** One visible whole-court booking, over all its slots. */
  | { kind: 'booking'; startLocal: LocalDateTime; endLocal: LocalDateTime; booking: Booking; slotCount: number }
  /** A free slot, or a slot where the two halves differ. */
  | { kind: 'slot'; startLocal: LocalDateTime; endLocal: LocalDateTime; slot: AvailabilitySlot; bookings: Booking[] }

const covers = (booking: Booking, slot: AvailabilitySlot) => booking.startLocal <= slot.startLocal && booking.endLocal > slot.startLocal

/**
 * Turns the day's slots into rows: runs of past or closed slots become one quiet row, and a whole-court booking becomes one block.
 * Half-court slots are never merged, because each half has its own content. `nowLocal` is the hall's wall clock.
 */
export function buildCalendarRows(slots: AvailabilitySlot[], bookings: Booking[], nowLocal: LocalDateTime): CalendarRow[] {
  const rows: CalendarRow[] = []
  for (const slot of slots) {
    const { startLocal, endLocal } = slot
    const last = rows.at(-1)
    const isAdjacent = last?.endLocal === startLocal
    const here = bookings.filter((b) => covers(b, slot))
    const whole = here.find((b) => b.area === 'Full')

    if (whole) {
      if (isAdjacent && last.kind === 'booking' && last.booking.id === whole.id) {
        last.endLocal = endLocal
        last.slotCount += 1
      } else rows.push({ kind: 'booking', startLocal, endLocal, booking: whole, slotCount: 1 })
    } else if (here.length === 0 && !slot.isAvailable && !slot.halfAAvailable && !slot.halfBAvailable) {
      const isPast = startLocal <= nowLocal
      if (isAdjacent && last.kind === 'closed' && last.isPast === isPast) last.endLocal = endLocal
      else rows.push({ kind: 'closed', startLocal, endLocal, isPast })
    } else rows.push({ kind: 'slot', startLocal, endLocal, slot, bookings: here })
  }
  return rows
}

/** The index of the row that contains `time` ("16:00"), or the last row before it. Rows are in time order. */
export function rowIndexAt(rows: Pick<CalendarRow, 'startLocal'>[], time: string): number {
  return rows.findLastIndex((row) => row.startLocal.slice(11, 16) <= time)
}

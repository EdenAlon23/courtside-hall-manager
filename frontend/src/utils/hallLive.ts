import type { Booking, CourtAvailability, IsoDate } from '../models/booking'

const HALL_TIME_ZONE = 'Asia/Jerusalem'

/** The hall's wall-clock time ("HH:MM"), whatever the browser's time zone. */
export function nowTimeInHall(now: Date = new Date()): string {
  return new Intl.DateTimeFormat('en-GB', { timeZone: HALL_TIME_ZONE, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(now)
}

/** What is on one half of a court at a moment. */
export type HalfOccupant =
  | { kind: 'free' }
  /** Taken by a booking this user may not see (another coach's): shown without any details. */
  | { kind: 'taken' }
  | { kind: 'booking'; booking: Booking }

export interface CourtOccupancy {
  /** True while one booking holds the whole court; then halfA and halfB are the same booking. */
  isFullCourt: boolean
  halfA: HalfOccupant
  halfB: HalfOccupant
  /** Outside opening hours (no slot covers the time). */
  isClosed: boolean
}

const minuteKey = (local: string) => local.slice(0, 16)

/**
 * Who is on each half at `date time`. Availability (public) says whether a half is busy; the bookings the user may see
 * put a team on it. A busy half with no visible booking stays an anonymous "taken".
 */
export function occupancyAt(court: CourtAvailability, bookings: Booking[], date: IsoDate, time: string): CourtOccupancy {
  const at = `${date}T${time}`
  const slot = court.slots.find((s) => minuteKey(s.startLocal) <= at && minuteKey(s.endLocal) > at)
  if (!slot) return { isFullCourt: false, halfA: { kind: 'free' }, halfB: { kind: 'free' }, isClosed: true }

  const active = bookings.filter(
    (b) => b.courtId === court.courtId && b.status !== 'Cancelled' && minuteKey(b.startLocal) <= at && minuteKey(b.endLocal) > at,
  )
  const full = active.find((b) => b.area === 'Full')
  if (full)
    return { isFullCourt: true, halfA: { kind: 'booking', booking: full }, halfB: { kind: 'booking', booking: full }, isClosed: false }

  // "Booked" ignores time: the *Available flags are false for every past slot, which would paint the past (and the
  // slot under way right now) as taken. Older API responses without the flags fall back to availability.
  const bookedA = slot.halfABooked ?? !slot.halfAAvailable
  const bookedB = slot.halfBBooked ?? !slot.halfBAvailable
  const half = (area: 'HalfA' | 'HalfB', isBooked: boolean): HalfOccupant => {
    const booking = active.find((b) => b.area === area)
    if (booking) return { kind: 'booking', booking }
    return isBooked ? { kind: 'taken' } : { kind: 'free' }
  }
  const halfA = half('HalfA', bookedA)
  const halfB = half('HalfB', bookedB)
  // A court that cannot be split is always shown as one area.
  if (!court.allowsHalfBooking) {
    const isBooked = slot.halfABooked !== undefined ? bookedA || bookedB : !slot.isAvailable
    const whole: HalfOccupant = isBooked ? { kind: 'taken' } : { kind: 'free' }
    return { isFullCourt: true, halfA: whole, halfB: whole, isClosed: false }
  }
  return { isFullCourt: false, halfA, halfB, isClosed: false }
}

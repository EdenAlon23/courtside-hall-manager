import type { Booking } from '../models/booking'
import type { HomeSummary } from '../models/home'
import { isAwaitingAnswer } from './rsvp'

/**
 * The name to greet someone by: the first name. A tagged demo account ("מנהל האולם (דמו)") is a title and not a first and last
 * name, so it is shown whole, without the tag.
 */
export function greetingName(fullName: string): string {
  const untagged = fullName.replace(/\s*\([^)]*\)\s*$/, '').trim()
  if (untagged && untagged !== fullName.trim()) return untagged
  return fullName.trim().split(/\s+/)[0] ?? ''
}

/** Events still waiting for the player's answer, besides the next one, which has its answer buttons on the page. */
export function otherEventsAwaiting(home: HomeSummary, now: number): number {
  const isNextCounted = home.nextEvent !== null && isAwaitingAnswer(home.nextEvent, now)
  return Math.max(0, home.eventsAwaitingMyAnswer - (isNextCounted ? 1 : 0))
}

export interface CourtBookings {
  courtId: string
  courtName: string
  bookings: Booking[]
}

/** Bookings grouped by court, courts by name ("court 2" before "court 10"), keeping the time order inside each court. */
export function groupByCourt(bookings: Booking[]): CourtBookings[] {
  const groups = new Map<string, CourtBookings>()
  for (const booking of bookings) {
    const group = groups.get(booking.courtId)
    if (group) group.bookings.push(booking)
    else groups.set(booking.courtId, { courtId: booking.courtId, courtName: booking.courtName, bookings: [booking] })
  }
  return [...groups.values()].sort((a, b) => a.courtName.localeCompare(b.courtName, undefined, { numeric: true }))
}

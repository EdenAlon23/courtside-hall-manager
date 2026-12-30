import type { AvailabilitySlot, Booking, CourtArea, CourtAvailability, IsoDate } from '../models/booking'
import { minutesBetween, toLocalDateTime } from './hallTime'

/**
 * Which parts of the court are already taken somewhere inside [start, start + duration), from the day's availability.
 * A hint only: the server re-checks inside the transaction and the DB constraint has the final word.
 */
export function takenAreasAt(court: CourtAvailability | undefined, date: IsoDate, startTime: string, durationMinutes: number): CourtArea[] {
  if (!court || !startTime || !Number.isFinite(durationMinutes)) return []
  const inside = slotsInside(court, date, startTime, durationMinutes)
  const taken: CourtArea[] = []
  // The half flags mean something only on a court that can be split: on any other court the server always sends false.
  if (court.allowsHalfBooking && inside.some((s) => !s.halfAAvailable)) taken.push('HalfA')
  if (court.allowsHalfBooking && inside.some((s) => !s.halfBAvailable)) taken.push('HalfB')
  if (inside.some((s) => !s.isAvailable)) taken.push('Full')
  return taken
}

/** The day's slots that [start, start + duration) touches. Compared at minute precision: the server sends seconds, the form does not. */
function slotsInside(court: CourtAvailability, date: IsoDate, startTime: string, durationMinutes: number): AvailabilitySlot[] {
  const start = toLocalDateTime(date, startTime)
  const end = toLocalDateTime(date, minutesToTime(minutesBetween('00:00', startTime) + durationMinutes))
  return court.slots.filter((s) => s.startLocal.slice(0, 16) < end && s.endLocal.slice(0, 16) > start)
}

/** Why a start time would not work for this area and length: a booking is in the way, or the time has passed. Null when it is free or unknown. */
export function startTimeMark(
  court: CourtAvailability | undefined,
  date: IsoDate,
  startTime: string,
  durationMinutes: number,
  area: CourtArea,
): 'taken' | 'unavailable' | null {
  if (!court || !takenAreasAt(court, date, startTime, durationMinutes).includes(area)) return null
  const isBooked = slotsInside(court, date, startTime, durationMinutes).some(
    // Older servers do not send the *Booked flags; then "taken" is the best reading.
    (s) => (area !== 'HalfB' && (s.halfABooked ?? true)) || (area !== 'HalfA' && (s.halfBBooked ?? true)),
  )
  return isBooked ? 'taken' : 'unavailable'
}

/** The day's availability as if `booking` were not there: when moving a booking, its own slot counts as free. */
export function withoutBooking(courts: CourtAvailability[], booking: Pick<Booking, 'courtId' | 'area' | 'startLocal' | 'endLocal'>): CourtAvailability[] {
  const freesA = booking.area !== 'HalfB'
  const freesB = booking.area !== 'HalfA'
  return courts.map((court) =>
    court.courtId !== booking.courtId
      ? court
      : {
          ...court,
          slots: court.slots.map((slot) => {
            if (slot.startLocal >= booking.endLocal || slot.endLocal <= booking.startLocal) return slot
            if (!court.allowsHalfBooking) return { ...slot, isAvailable: true, halfABooked: false, halfBBooked: false }
            const halfAAvailable = slot.halfAAvailable || freesA
            const halfBAvailable = slot.halfBAvailable || freesB
            return {
              ...slot,
              halfAAvailable,
              halfBAvailable,
              isAvailable: halfAAvailable && halfBAvailable,
              halfABooked: freesA ? false : (slot.halfABooked ?? !slot.halfAAvailable),
              halfBBooked: freesB ? false : (slot.halfBBooked ?? !slot.halfBAvailable),
            }
          }),
        },
  )
}

function minutesToTime(total: number): string {
  const clamped = Math.min(total, 24 * 60 - 1)
  return `${String(Math.floor(clamped / 60)).padStart(2, '0')}:${String(clamped % 60).padStart(2, '0')}`
}

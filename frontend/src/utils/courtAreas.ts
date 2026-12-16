import type { CourtArea, CourtAvailability, IsoDate } from '../models/booking'
import { minutesBetween, toLocalDateTime } from './hallTime'

/**
 * Which parts of the court are already taken somewhere inside [start, start + duration), from the day's availability.
 * A hint only: the server re-checks inside the transaction and the DB constraint has the final word.
 */
export function takenAreasAt(court: CourtAvailability | undefined, date: IsoDate, startTime: string, durationMinutes: number): CourtArea[] {
  if (!court || !startTime || !Number.isFinite(durationMinutes)) return []
  const start = toLocalDateTime(date, startTime)
  const endTime = minutesToTime(minutesBetween('00:00', startTime) + durationMinutes)
  const end = toLocalDateTime(date, endTime)
  // Compare at minute precision: the server sends seconds ("T18:00:00"), the form builds "T18:00".
  const inside = court.slots.filter((s) => s.startLocal.slice(0, 16) < end && s.endLocal.slice(0, 16) > start)
  const taken: CourtArea[] = []
  if (inside.some((s) => !s.halfAAvailable)) taken.push('HalfA')
  if (inside.some((s) => !s.halfBAvailable)) taken.push('HalfB')
  if (taken.length > 0 || inside.some((s) => !s.isAvailable)) taken.push('Full')
  return taken
}

function minutesToTime(total: number): string {
  const clamped = Math.min(total, 24 * 60 - 1)
  return `${String(Math.floor(clamped / 60)).padStart(2, '0')}:${String(clamped % 60).padStart(2, '0')}`
}

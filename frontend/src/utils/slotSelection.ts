import type { AvailabilitySlot, CourtArea, CourtAvailability, IsoDate } from '../models/booking'
import { dateOf, minutesBetween, timeOf } from './hallTime'

/** The longest booking the server accepts. */
export const MAX_BOOKING_MINUTES = 480
/** The form's usual length when nobody chose one. */
const DEFAULT_BOOKING_MINUTES = 120

/** The hours someone marked on one court, before the booking form opens. */
export interface SlotSelection {
  courtId: string
  courtName: string
  date: IsoDate
  startTime: string
  minutes: number
  area: CourtArea
}

const AREAS: CourtArea[] = ['Full', 'HalfA', 'HalfB']
const DAY_MINUTES = 24 * 60

const isFreeIn = (slot: AvailabilitySlot, area: CourtArea): boolean =>
  slot.isAvailable || (area === 'HalfA' && slot.halfAAvailable) || (area === 'HalfB' && slot.halfBAvailable)

/** `+ DAY_MINUTES`: a slot that ends at midnight ends at "00:00". */
const lengthOf = (slot: AvailabilitySlot): number => (minutesBetween(timeOf(slot.startLocal), timeOf(slot.endLocal)) + DAY_MINUTES) % DAY_MINUTES

const totalOf = (slots: AvailabilitySlot[]): number => slots.reduce((sum, slot) => sum + lengthOf(slot), 0)

/** The consecutive free slots of one area from `time` on, until something is in the way or the hall closes. */
function freeRun(court: CourtAvailability, time: string, area: CourtArea): AvailabilitySlot[] {
  const run: AvailabilitySlot[] = []
  for (const slot of court.slots.slice(Math.max(0, court.slots.findIndex((s) => timeOf(s.startLocal) === time)))) {
    const isNext = run.length === 0 ? timeOf(slot.startLocal) === time : run.at(-1)?.endLocal === slot.startLocal
    if (!isNext || !isFreeIn(slot, area)) break
    run.push(slot)
  }
  return run
}

/** The shortest length from the start of `run` that is at least `minutes`, or null when the run is too short. */
function lengthAtLeast(run: AvailabilitySlot[], minutes: number): number | null {
  let total = 0
  for (const slot of run) {
    total += lengthOf(slot)
    if (total >= minutes) return total
  }
  return null
}

/** What a new booking at `time` would take: the whole court when it is free for the minimum length, otherwise a free half. */
function areaAt(court: CourtAvailability, time: string, minMinutes: number): CourtArea | null {
  return AREAS.find((area) => lengthAtLeast(freeRun(court, time, area), minMinutes) !== null) ?? null
}

function startAt(court: CourtAvailability, slot: AvailabilitySlot, minMinutes: number): SlotSelection | null {
  const startTime = timeOf(slot.startLocal)
  const area = areaAt(court, startTime, minMinutes)
  const minutes = area && lengthAtLeast(freeRun(court, startTime, area), minMinutes)
  if (!area || !minutes) return null
  return { courtId: court.courtId, courtName: court.courtName, date: dateOf(slot.startLocal), startTime, minutes, area }
}

/** The selection from its start up to and including `time`, or null when that is not one free range of at most `maxMinutes`. */
function extendTo(court: CourtAvailability, selection: SlotSelection, time: string, minMinutes: number, maxMinutes: number): SlotSelection | null {
  const run = freeRun(court, selection.startTime, selection.area)
  const last = run.findIndex((slot) => timeOf(slot.startLocal) === time)
  const minimum = lengthAtLeast(run, minMinutes)
  if (last === -1 || minimum === null) return null
  const minutes = Math.max(totalOf(run.slice(0, last + 1)), minimum)
  return minutes > maxMinutes ? null : { ...selection, minutes }
}

/**
 * What is selected after a press on the slot at `time` (docs/api-contracts/player-booking.md, "Choosing hours").
 * The start again clears; a later hour ends the range there; anything else starts again at the pressed hour.
 * A press that can do nothing returns `current` itself, so the caller can tell.
 */
export function pressSlot(
  court: CourtAvailability,
  current: SlotSelection | null,
  time: string,
  minMinutes: number,
  maxMinutes = MAX_BOOKING_MINUTES,
): SlotSelection | null {
  const slot = court.slots.find((s) => timeOf(s.startLocal) === time)
  if (!slot) return current
  if (current?.courtId === court.courtId && current.date === dateOf(slot.startLocal)) {
    if (time === current.startTime) return null
    const extended = time > current.startTime ? extendTo(court, current, time, minMinutes, maxMinutes) : null
    if (extended) return extended
  }
  return startAt(court, slot, minMinutes) ?? current
}

/** True when a press on `time` would change something. A free slot too close to the next booking can only end a range. */
export function canPressSlot(court: CourtAvailability, current: SlotSelection | null, time: string, minMinutes: number): boolean {
  // Inside the selection a press may leave it as it is (the first hour of a one-hour minimum), but the slot is not "too short".
  return isSlotSelected(current, court.courtId, time) || pressSlot(court, current, time, minMinutes) !== current
}

export function isSlotSelected(selection: SlotSelection | null, courtId: string, time: string): boolean {
  if (selection?.courtId !== courtId) return false
  const offset = minutesBetween(selection.startTime, time)
  return offset >= 0 && offset < selection.minutes
}

/** False once someone else took part of the selected hours, or they have passed. */
export function isSelectionFree(court: CourtAvailability | undefined, selection: SlotSelection): boolean {
  return court !== undefined && totalOf(freeRun(court, selection.startTime, selection.area)) >= selection.minutes
}

/** Two hours when they are free, otherwise as much of them as fits before the next taken slot (never under the minimum). */
export function fittingMinutes(court: CourtAvailability, time: string, area: CourtArea, minMinutes: number): number {
  const run = freeRun(court, time, area)
  let minutes = lengthAtLeast(run, minMinutes) ?? minMinutes
  for (let count = 1; count <= run.length; count++) {
    const total = totalOf(run.slice(0, count))
    if (total > minutes && total <= DEFAULT_BOOKING_MINUTES) minutes = total
  }
  return minutes
}

/** Where a booking at `time` fits: the preferred court if it does, else the first whole court, else a half. */
export function freeCourtAt(
  courts: CourtAvailability[],
  time: string,
  minMinutes: number,
  preferredCourtId: string | null,
): { court: CourtAvailability; area: CourtArea } | null {
  const free = courts.flatMap((court) => {
    const area = areaAt(court, time, minMinutes)
    return area ? [{ court, area }] : []
  })
  return free.find((f) => f.court.courtId === preferredCourtId) ?? free.find((f) => f.area === 'Full') ?? free[0] ?? null
}

/** The first time of the day when some court can be booked. */
export function firstFreeStart(courts: CourtAvailability[], minMinutes: number, preferredCourtId: string | null) {
  const times = [...new Set(courts.flatMap((court) => court.slots.map((slot) => timeOf(slot.startLocal))))].sort()
  for (const time of times) {
    const found = freeCourtAt(courts, time, minMinutes, preferredCourtId)
    if (found) return { ...found, time }
  }
  return null
}

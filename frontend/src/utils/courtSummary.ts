import type { CourtArea, CourtAvailability } from '../models/booking'
import { timeOf } from './hallTime'

/** One bookable start time in a court's day: the whole court, or only one half of it. */
export interface FreeStart {
  time: string
  area: CourtArea
}

/** A run of consecutive free slots, e.g. 18:00–21:00 (end is when the last free slot ends). */
export interface FreeRange {
  start: string
  end: string
  /** 'Full' when the whole court is free for the run; a half when only that half is. */
  area: CourtArea
}

export interface CourtDaySummary {
  totalSlots: number
  /** Slots where the whole court is free. */
  fullFree: number
  /** Slots where only one half is free. */
  halfFree: number
  /** 0..1, counting a free half as half a slot. Drives the "how open is this court" meter. */
  openShare: number
  ranges: FreeRange[]
  starts: FreeStart[]
}

const areaOf = (slot: CourtAvailability['slots'][number]): CourtArea | null =>
  slot.isAvailable ? 'Full' : slot.halfAAvailable ? 'HalfA' : slot.halfBAvailable ? 'HalfB' : null

/**
 * What a coach needs to decide on a court at a glance: how much of the day is open and the free windows.
 * Past slots arrive as unavailable from the API, so a day in progress only shows what can still be booked.
 */
export function summarizeCourtDay(court: CourtAvailability): CourtDaySummary {
  const ranges: FreeRange[] = []
  const starts: FreeStart[] = []
  let fullFree = 0
  let halfFree = 0

  for (const slot of court.slots) {
    const area = areaOf(slot)
    if (!area) continue
    if (area === 'Full') fullFree++
    else halfFree++
    starts.push({ time: timeOf(slot.startLocal), area })

    const last = ranges.at(-1)
    if (last && last.end === timeOf(slot.startLocal) && last.area === area) last.end = timeOf(slot.endLocal)
    else ranges.push({ start: timeOf(slot.startLocal), end: timeOf(slot.endLocal), area })
  }

  const totalSlots = court.slots.length
  return {
    totalSlots,
    fullFree,
    halfFree,
    openShare: totalSlots === 0 ? 0 : (fullFree + halfFree / 2) / totalSlots,
    ranges,
    starts,
  }
}

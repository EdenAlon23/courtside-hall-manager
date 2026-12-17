import { describe, expect, it } from 'vitest'
import type { AvailabilitySlot, CourtAvailability } from '../models/booking'
import { summarizeCourtDay } from './courtSummary'

const slot = (start: string, end: string, full: boolean, a = full, b = full): AvailabilitySlot => ({
  startLocal: `2026-12-18T${start}`,
  endLocal: `2026-12-18T${end}`,
  isAvailable: full,
  halfAAvailable: a,
  halfBAvailable: b,
})

const court = (slots: AvailabilitySlot[]): CourtAvailability => ({ courtId: 'c1', courtName: 'Court 1', allowsHalfBooking: true, slots })

describe('summarizeCourtDay', () => {
  it('merges consecutive free slots into ranges and splits on a taken slot', () => {
    const summary = summarizeCourtDay(
      court([slot('17:00', '17:30', true), slot('17:30', '18:00', true), slot('18:00', '18:30', false), slot('18:30', '19:00', true)]),
    )
    expect(summary.ranges).toEqual([
      { start: '17:00', end: '18:00', area: 'Full' },
      { start: '18:30', end: '19:00', area: 'Full' },
    ])
    expect(summary.fullFree).toBe(3)
    expect(summary.openShare).toBe(0.75)
  })

  it('reports a half that is still free as its own range and counts it as half a slot', () => {
    const summary = summarizeCourtDay(court([slot('20:00', '20:30', false, false, true), slot('20:30', '21:00', false)]))
    expect(summary.ranges).toEqual([{ start: '20:00', end: '20:30', area: 'HalfB' }])
    expect(summary.starts).toEqual([{ time: '20:00', area: 'HalfB' }])
    expect(summary.halfFree).toBe(1)
    expect(summary.openShare).toBe(0.25)
  })

  it('handles a fully booked or past day', () => {
    const summary = summarizeCourtDay(court([slot('21:00', '21:30', false)]))
    expect(summary.ranges).toEqual([])
    expect(summary.openShare).toBe(0)
  })
})

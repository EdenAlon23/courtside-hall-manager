import { describe, expect, it } from 'vitest'
import type { CourtAvailability } from '../models/booking'
import { takenAreasAt } from './courtAreas'

const slot = (start: string, end: string, a: boolean, b: boolean) => ({
  startLocal: `2027-01-12T${start}:00`,
  endLocal: `2027-01-12T${end}:00`,
  isAvailable: a && b,
  halfAAvailable: a,
  halfBAvailable: b,
})

const court: CourtAvailability = {
  courtId: 'c1',
  courtName: 'מגרש 1',
  allowsHalfBooking: true,
  slots: [slot('17:30', '18:00', false, false), slot('18:00', '18:30', true, true), slot('18:30', '19:00', false, true)],
}

describe('takenAreasAt', () => {
  it('ignores a booking that ends exactly when the requested time starts', () => {
    expect(takenAreasAt(court, '2027-01-12', '18:00', 30)).toEqual([])
  })

  it('marks the taken half and the full court when one half is busy inside the range', () => {
    expect(takenAreasAt(court, '2027-01-12', '18:00', 60)).toEqual(['HalfA', 'Full'])
  })

  it('returns nothing without a court', () => {
    expect(takenAreasAt(undefined, '2027-01-12', '18:00', 60)).toEqual([])
  })
})

import { describe, expect, it } from 'vitest'
import type { CourtAvailability } from '../models/booking'
import { startTimeMark, takenAreasAt, withoutBooking } from './courtAreas'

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

/** As the server sends a court that cannot be split: the halves are never available, whatever the whole court is. */
const smallCourt: CourtAvailability = {
  ...court,
  courtId: 'c3',
  allowsHalfBooking: false,
  slots: [
    { ...slot('18:00', '18:30', false, false), isAvailable: true, halfABooked: false, halfBBooked: false },
    { ...slot('18:30', '19:00', false, false), halfABooked: true, halfBBooked: true },
  ],
}

describe('a court that cannot be split', () => {
  it('is free when the whole court is available, although both halves are not', () => {
    expect(takenAreasAt(smallCourt, '2027-01-12', '18:00', 30)).toEqual([])
    expect(startTimeMark(smallCourt, '2027-01-12', '18:00', 30, 'Full')).toBeNull()
    expect(startTimeMark(smallCourt, '2027-01-12', '18:30', 30, 'Full')).toBe('taken')
  })
})

describe('withoutBooking', () => {
  const at = { startLocal: '2027-01-12T17:30:00', endLocal: '2027-01-12T18:00:00' }

  it('frees only the half that the moved booking holds', () => {
    const [freed] = withoutBooking([court], { courtId: 'c1', area: 'HalfA', ...at })
    expect(freed?.slots[0]).toMatchObject({
      isAvailable: false,
      halfAAvailable: true,
      halfBAvailable: false,
      halfABooked: false,
      halfBBooked: true,
    })
    expect(takenAreasAt(freed, '2027-01-12', '17:30', 30)).toEqual(['HalfB', 'Full'])
    // The slots outside the booking, and other courts, stay as they were.
    expect(freed?.slots.slice(1)).toEqual(court.slots.slice(1))
    expect(withoutBooking([smallCourt], { courtId: 'c1', area: 'HalfA', ...at })).toEqual([smallCourt])
  })

  it('frees the whole of a court that cannot be split, without offering its halves', () => {
    const own = { courtId: 'c3', area: 'Full', startLocal: '2027-01-12T18:30:00', endLocal: '2027-01-12T19:00:00' } as const
    const [freed] = withoutBooking([smallCourt], own)
    expect(freed?.slots[1]).toMatchObject({ isAvailable: true, halfAAvailable: false, halfBAvailable: false })
    expect(startTimeMark(freed, '2027-01-12', '18:00', 60, 'Full')).toBeNull()
  })
})

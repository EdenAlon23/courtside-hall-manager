import { describe, expect, it } from 'vitest'
import type { Booking, CourtAvailability } from '../models/booking'
import { nowTimeInHall, occupancyAt } from './hallLive'

const court: CourtAvailability = {
  courtId: 'c1',
  courtName: 'מגרש 1',
  allowsHalfBooking: true,
  slots: [
    { startLocal: '2027-01-12T18:00:00', endLocal: '2027-01-12T18:30:00', isAvailable: false, halfAAvailable: false, halfBAvailable: true },
    {
      startLocal: '2027-01-12T18:30:00',
      endLocal: '2027-01-12T19:00:00',
      isAvailable: false,
      halfAAvailable: false,
      halfBAvailable: false,
    },
  ],
}

const booking = (over: Partial<Booking>): Booking =>
  ({
    id: 'b1',
    courtId: 'c1',
    courtName: 'מגרש 1',
    area: 'HalfA',
    teamId: 't1',
    teamName: 'הפועל',
    teamColor: '#F97316',
    startLocal: '2027-01-12T18:00:00',
    endLocal: '2027-01-12T19:00:00',
    status: 'Confirmed',
    ...over,
  }) as Booking

describe('occupancyAt', () => {
  it('puts the visible team on its half and leaves the other half free', () => {
    const o = occupancyAt(court, [booking({})], '2027-01-12', '18:10')
    expect(o.halfA).toMatchObject({ kind: 'booking', booking: { teamName: 'הפועל' } })
    expect(o.halfB).toEqual({ kind: 'free' })
  })

  it('shows a half busy with a booking the user cannot see as anonymous "taken"', () => {
    const o = occupancyAt(court, [booking({})], '2027-01-12', '18:40')
    expect(o.halfB).toEqual({ kind: 'taken' })
  })

  it('treats a full-court booking as one occupant on both halves', () => {
    const o = occupancyAt(court, [booking({ area: 'Full' })], '2027-01-12', '18:40')
    expect(o.isFullCourt).toBe(true)
    expect(o.halfA).toEqual(o.halfB)
  })

  it('ignores a booking that ended exactly now, and says closed outside opening hours', () => {
    expect(occupancyAt(court, [booking({ endLocal: '2027-01-12T18:30:00' })], '2027-01-12', '18:30').halfA).toEqual({ kind: 'taken' })
    expect(occupancyAt(court, [], '2027-01-12', '23:00').isClosed).toBe(true)
  })
})

describe('occupancyAt on a court that cannot be split', () => {
  it('shows one area, free or taken', () => {
    const small = { ...court, allowsHalfBooking: false }
    expect(occupancyAt(small, [], '2027-01-12', '18:40')).toMatchObject({ isFullCourt: true, halfA: { kind: 'taken' } })
  })
})

describe('nowTimeInHall', () => {
  it('shows a past or current slot with no booking as free, not taken', () => {
    // The API marks every past slot unavailable; the Booked flags tell "nobody there" from "someone there".
    const past: CourtAvailability = {
      ...court,
      slots: [
        {
          startLocal: '2027-01-12T18:00:00',
          endLocal: '2027-01-12T18:30:00',
          isAvailable: false,
          halfAAvailable: false,
          halfBAvailable: false,
          halfABooked: false,
          halfBBooked: true,
        },
      ],
    }
    const o = occupancyAt(past, [], '2027-01-12', '18:10')
    expect(o.halfA).toEqual({ kind: 'free' })
    expect(o.halfB).toEqual({ kind: 'taken' })
    expect(occupancyAt({ ...past, allowsHalfBooking: false }, [], '2027-01-12', '18:10').halfA).toEqual({ kind: 'taken' })
  })

  it('uses Israel time whatever the browser zone', () => {
    expect(nowTimeInHall(new Date('2027-01-12T16:05:00Z'))).toBe('18:05')
  })
})

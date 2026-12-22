import { describe, expect, it } from 'vitest'
import type { WeekAvailability } from '../models/booking'
import { countFreeHours } from './weekAvailability'

function week(statusesByDay: WeekAvailability['days'][number]['hours'][number]['status'][][]): WeekAvailability {
  return {
    start: '2027-01-03',
    courtId: 'c1',
    courtName: 'מגרש 1',
    allowsHalfBooking: true,
    days: statusesByDay.map((statuses, i) => ({
      date: `2027-01-0${3 + i}`,
      hours: statuses.map((status, h) => ({ hour: 7 + h, status })),
    })),
  }
}

describe('countFreeHours', () => {
  it('counts only Free hours, across all days', () => {
    const w = week([
      ['Free', 'Partial', 'Taken'],
      ['Free', 'Free', 'Unavailable'],
    ])
    expect(countFreeHours(w)).toBe(3)
  })

  it('is 0 when nothing is free', () => {
    const w = week([['Taken', 'Unavailable', 'Partial']])
    expect(countFreeHours(w)).toBe(0)
  })
})

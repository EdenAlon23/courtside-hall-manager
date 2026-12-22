import { describe, expect, it } from 'vitest'
import { attendanceRanges, formatGoingRate, goingRateBarWidth } from './attendanceReport'

describe('attendanceRanges', () => {
  it('builds the last-30, last-90 and last-year ranges, all ending today, within the 366-day API limit', () => {
    const ranges = attendanceRanges('2027-03-10')
    expect(ranges).toEqual([
      { key: 'last30', label: '30 הימים האחרונים', from: '2027-02-09', to: '2027-03-10' },
      { key: 'last90', label: '90 הימים האחרונים', from: '2026-12-11', to: '2027-03-10' },
      { key: 'lastYear', label: 'השנה האחרונה', from: '2026-03-11', to: '2027-03-10' },
    ])
    for (const range of ranges) {
      const days = (Date.parse(`${range.to}T00:00:00Z`) - Date.parse(`${range.from}T00:00:00Z`)) / 86_400_000 + 1
      expect(days).toBeLessThanOrEqual(366)
    }
  })
})

describe('formatGoingRate', () => {
  it('formats a fraction as a percentage with one decimal', () => {
    expect(formatGoingRate(0.625)).toBe('62.5%')
  })

  it('shows a dash when there is nothing to rate', () => {
    expect(formatGoingRate(null)).toBe('–')
  })
})

describe('goingRateBarWidth', () => {
  it('scales a fraction to a 0-100 bar width', () => {
    expect(goingRateBarWidth(0.625)).toBe(63)
  })

  it('is zero when there is nothing to rate', () => {
    expect(goingRateBarWidth(null)).toBe(0)
  })
})

import { describe, expect, it } from 'vitest'
import type { UtilizationCell } from '../models/report'
import {
  buildHeatmap,
  findBusiestAndQuietest,
  formatHours,
  formatUtilization,
  formatUtilizationCompact,
  hourRangeLabel,
  utilizationRanges,
} from './utilizationReport'

const cell = (dayOfWeek: UtilizationCell['dayOfWeek'], hour: number, utilization: number): UtilizationCell => ({
  dayOfWeek,
  hour,
  bookedHours: 0,
  availableHours: 1,
  utilization,
})

describe('utilizationRanges', () => {
  it('builds the last 7, last 30 and next 7 days ending or starting today', () => {
    const ranges = utilizationRanges('2027-01-31')
    expect(ranges).toEqual([
      { key: 'last7', label: '7 הימים האחרונים', from: '2027-01-25', to: '2027-01-31' },
      { key: 'last30', label: '30 הימים האחרונים', from: '2027-01-02', to: '2027-01-31' },
      { key: 'next7', label: '7 הימים הקרובים', from: '2027-01-31', to: '2027-02-06' },
    ])
  })
})

describe('buildHeatmap', () => {
  it('groups cells into the weekdays and hours that occur, in order', () => {
    const cells = [cell('Monday', 20, 0.5), cell('Sunday', 18, 0.3), cell('Sunday', 7, 0)]
    const grid = buildHeatmap(cells)

    expect(grid.days).toEqual(['Sunday', 'Monday'])
    expect(grid.hours).toEqual([7, 18, 20])
    expect(grid.cellAt('Sunday', 18)?.utilization).toBe(0.3)
    expect(grid.cellAt('Monday', 7)).toBeUndefined()
  })

  it('returns an empty grid for no cells', () => {
    const grid = buildHeatmap([])
    expect(grid.days).toEqual([])
    expect(grid.hours).toEqual([])
  })
})

describe('findBusiestAndQuietest', () => {
  it('picks the highest and lowest utilization cells', () => {
    const cells = [cell('Sunday', 18, 0.6), cell('Sunday', 7, 0.1), cell('Monday', 20, 0.9)]
    const { busiest, quietest } = findBusiestAndQuietest(cells)
    expect(busiest).toEqual(cell('Monday', 20, 0.9))
    expect(quietest).toEqual(cell('Sunday', 7, 0.1))
  })

  it('keeps the earlier cell on a tie', () => {
    const cells = [cell('Sunday', 18, 0.5), cell('Monday', 9, 0.5)]
    const { busiest, quietest } = findBusiestAndQuietest(cells)
    expect(busiest).toEqual(cell('Sunday', 18, 0.5))
    expect(quietest).toEqual(cell('Sunday', 18, 0.5))
  })

  it('returns nulls for no cells', () => {
    expect(findBusiestAndQuietest([])).toEqual({ busiest: null, quietest: null })
  })
})

describe('formatting', () => {
  it('formats utilization to one decimal and compactly', () => {
    expect(formatUtilization(0.2087)).toBe('20.9%')
    expect(formatUtilizationCompact(0.2087)).toBe('21%')
    expect(formatUtilizationCompact(0)).toBe('0%')
  })

  it('strips a trailing zero from hours already rounded to 2 digits', () => {
    expect(formatHours(310.5)).toBe('310.5')
    expect(formatHours(120)).toBe('120')
    expect(formatHours(0)).toBe('0')
  })

  it('writes an hour as its LTR time range', () => {
    expect(hourRangeLabel(18)).toBe('⁦18:00–19:00⁩')
    expect(hourRangeLabel(23)).toBe('⁦23:00–00:00⁩')
  })
})

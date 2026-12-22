import { describe, expect, it } from 'vitest'
import type { DayOfWeek } from '../models/booking'
import type { UtilizationCell } from '../models/report'
import {
  buildHeatmap,
  describeBusiestAndQuietest,
  findBusiestAndQuietest,
  formatHours,
  formatUtilization,
  formatUtilizationCompact,
  hourRangeLabel,
  utilizationRanges,
} from './utilizationReport'

const DAY_LABELS: Record<DayOfWeek, string> = {
  Sunday: 'ראשון',
  Monday: 'שני',
  Tuesday: 'שלישי',
  Wednesday: 'רביעי',
  Thursday: 'חמישי',
  Friday: 'שישי',
  Saturday: 'שבת',
}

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
  it('picks the highest and lowest utilization cells, each with a tie count of 1', () => {
    const cells = [cell('Sunday', 18, 0.6), cell('Sunday', 7, 0.1), cell('Monday', 20, 0.9)]
    const { busiest, quietest } = findBusiestAndQuietest(cells)
    expect(busiest).toEqual({ cell: cell('Monday', 20, 0.9), tieCount: 1 })
    expect(quietest).toEqual({ cell: cell('Sunday', 7, 0.1), tieCount: 1 })
  })

  it('keeps the earliest cell as the representative on a tie, and counts every tied cell', () => {
    const cells = [cell('Sunday', 18, 0.5), cell('Monday', 9, 0.5)]
    const { busiest, quietest } = findBusiestAndQuietest(cells)
    expect(busiest).toEqual({ cell: cell('Sunday', 18, 0.5), tieCount: 2 })
    expect(quietest).toEqual({ cell: cell('Sunday', 18, 0.5), tieCount: 2 })
  })

  it('counts every hour tied for quietest, not just the first, when dozens of hours are empty', () => {
    const cells = [
      cell('Sunday', 18, 0.6),
      cell('Sunday', 7, 0),
      cell('Monday', 7, 0),
      cell('Monday', 8, 0),
      cell('Tuesday', 7, 0),
    ]
    const { quietest } = findBusiestAndQuietest(cells)
    expect(quietest).toEqual({ cell: cell('Sunday', 7, 0), tieCount: 4 })
  })

  it('returns nulls for no cells', () => {
    expect(findBusiestAndQuietest([])).toEqual({ busiest: null, quietest: null })
  })
})

describe('describeBusiestAndQuietest', () => {
  it('names a single busiest and single quietest hour when neither ties', () => {
    const extreme = findBusiestAndQuietest([cell('Sunday', 18, 0.6333), cell('Monday', 9, 0.1)])
    expect(describeBusiestAndQuietest(extreme, DAY_LABELS)).toBe(
      'השעה העמוסה ביותר היא ראשון ⁦18:00–19:00⁩ (63.3%), והשקטה ביותר היא שני ⁦09:00–10:00⁩ (10.0%).',
    )
  })

  it('says how many hours tie for quietest instead of naming one, when dozens of hours are empty', () => {
    const cells = [
      cell('Sunday', 18, 0.6),
      cell('Sunday', 7, 0),
      cell('Monday', 7, 0),
      cell('Monday', 8, 0),
      cell('Tuesday', 7, 0),
    ]
    const extreme = findBusiestAndQuietest(cells)
    const sentence = describeBusiestAndQuietest(extreme, DAY_LABELS)
    expect(sentence).toBe('השעה העמוסה ביותר היא ראשון ⁦18:00–19:00⁩ (60.0%), ו-4 שעות השבוע שקטות ביותר במידה שווה (0.0%).')
    expect(sentence).not.toContain('ראשון ⁦07:00')
  })

  it('says how many hours tie for busiest when several hours tie there instead', () => {
    const cells = [cell('Sunday', 18, 0.9), cell('Monday', 9, 0.9), cell('Tuesday', 7, 0.1)]
    const extreme = findBusiestAndQuietest(cells)
    expect(describeBusiestAndQuietest(extreme, DAY_LABELS)).toBe(
      '2 שעות השבוע עמוסות ביותר במידה שווה (90.0%), והשקטה ביותר היא שלישי ⁦07:00–08:00⁩ (10.0%).',
    )
  })

  it('collapses into one clause when every open hour has the same utilization', () => {
    const extreme = findBusiestAndQuietest([cell('Sunday', 18, 0.3), cell('Monday', 9, 0.3)])
    expect(describeBusiestAndQuietest(extreme, DAY_LABELS)).toBe('כל השעות הפתוחות בטווח מנוצלות באותה מידה (30.0%).')
  })

  it('returns null when there are no cells', () => {
    expect(describeBusiestAndQuietest({ busiest: null, quietest: null }, DAY_LABELS)).toBeNull()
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

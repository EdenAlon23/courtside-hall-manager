import type { DayOfWeek, IsoDate } from '../models/booking'
import type { UtilizationCell } from '../models/report'
import { addDays } from './hallTime'
import { t } from '../i18n'

export type UtilizationRangeKey = 'last7' | 'last30' | 'next7'

export interface UtilizationRangeOption {
  key: UtilizationRangeKey
  label: string
  from: IsoDate
  to: IsoDate
}

/** The three fixed ranges of the screen (API contract: last 7 days, last 30 days, next 7 days), from today in the hall's calendar. */
export function utilizationRanges(today: IsoDate): UtilizationRangeOption[] {
  return [
    { key: 'last7', label: t('7 הימים האחרונים'), from: addDays(today, -6), to: today },
    { key: 'last30', label: t('30 הימים האחרונים'), from: addDays(today, -29), to: today },
    { key: 'next7', label: t('7 הימים הקרובים'), from: today, to: addDays(today, 6) },
  ]
}

const DAY_ORDER: DayOfWeek[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

export interface HeatmapGrid {
  days: DayOfWeek[]
  hours: number[]
  cellAt: (day: DayOfWeek, hour: number) => UtilizationCell | undefined
}

/** Groups the flat cell list the API returns (already Sunday to Saturday, then by hour) into a day x hour grid for the heatmap table. */
export function buildHeatmap(cells: UtilizationCell[]): HeatmapGrid {
  const days = DAY_ORDER.filter((day) => cells.some((cell) => cell.dayOfWeek === day))
  const hours = [...new Set(cells.map((cell) => cell.hour))].sort((a, b) => a - b)
  const lookup = new Map(cells.map((cell) => [`${cell.dayOfWeek}-${cell.hour}`, cell]))
  return { days, hours, cellAt: (day, hour) => lookup.get(`${day}-${hour}`) }
}

export interface BusiestQuietest {
  busiest: UtilizationCell | null
  quietest: UtilizationCell | null
}

/**
 * The busiest and quietest open hour of the week in range, for the one-sentence summary.
 * A tie keeps the earlier cell, since the API already orders `cells` Sunday to Saturday, then by hour.
 */
export function findBusiestAndQuietest(cells: UtilizationCell[]): BusiestQuietest {
  if (cells.length === 0) return { busiest: null, quietest: null }
  let busiest = cells[0] as UtilizationCell
  let quietest = cells[0] as UtilizationCell
  for (const cell of cells) {
    if (cell.utilization > busiest.utilization) busiest = cell
    if (cell.utilization < quietest.utilization) quietest = cell
  }
  return { busiest, quietest }
}

/** 0.2087 -> "20.9%". */
export const formatUtilization = (value: number): string => `${(value * 100).toFixed(1)}%`

/** 0.2087 -> "21%": compact enough for a heatmap cell. */
export const formatUtilizationCompact = (value: number): string => `${Math.round(value * 100)}%`

/** Strips a trailing zero from an hours value the API already rounded to 2 digits: 120.50 -> "120.5", 120.00 -> "120". */
export function formatHours(value: number): string {
  const rounded = Math.round(value * 100) / 100
  return rounded % 1 === 0 ? String(rounded) : rounded.toFixed(2).replace(/0$/, '')
}

/** 18 -> "18:00-19:00", wrapped in Unicode LTR isolates so it reads left-to-right inside Hebrew text. */
export function hourRangeLabel(hour: number): string {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `⁦${pad(hour)}:00–${pad((hour + 1) % 24)}:00⁩`
}

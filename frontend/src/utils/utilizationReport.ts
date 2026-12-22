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

/** One extreme (busiest or quietest) of the week in range: its cell, and how many cells share that same utilization. */
export interface ExtremeHour {
  cell: UtilizationCell
  /** 1 when this cell alone has the extreme value; more when several hours tie for it. */
  tieCount: number
}

export interface BusiestQuietest {
  busiest: ExtremeHour | null
  quietest: ExtremeHour | null
}

/**
 * The busiest and quietest open hour of the week in range, for the one-sentence summary, plus how many hours tie
 * for each extreme. A range with dozens of empty hours ties dozens of cells at 0% for quietest; naming only the
 * first of them (see `describeBusiestAndQuietest`) would misleadingly suggest it is the one dead hour.
 * On a tie the representative cell is the earliest one, since the API already orders `cells` Sunday to Saturday,
 * then by hour.
 */
export function findBusiestAndQuietest(cells: UtilizationCell[]): BusiestQuietest {
  if (cells.length === 0) return { busiest: null, quietest: null }
  const utilizations = cells.map((cell) => cell.utilization)
  const maxUtilization = Math.max(...utilizations)
  const minUtilization = Math.min(...utilizations)
  const busiestCells = cells.filter((cell) => cell.utilization === maxUtilization)
  const quietestCells = cells.filter((cell) => cell.utilization === minUtilization)
  return {
    busiest: { cell: busiestCells[0] as UtilizationCell, tieCount: busiestCells.length },
    quietest: { cell: quietestCells[0] as UtilizationCell, tieCount: quietestCells.length },
  }
}

/**
 * The one-sentence summary that names the busiest and quietest hour of the range (API contract's "Screen" section).
 * When several hours tie for an extreme, naming one of them arbitrarily is misleading (e.g. "Sunday 07:00-08:00
 * (0.0%)" when 40 other hours are also empty), so that side of the sentence instead says how many hours tie.
 * When every open hour in range has the exact same utilization, busiest and quietest collapse into one clause.
 */
export function describeBusiestAndQuietest(extreme: BusiestQuietest, dayLabels: Record<DayOfWeek, string>): string | null {
  const { busiest, quietest } = extreme
  if (!busiest || !quietest) return null

  if (busiest.cell.utilization === quietest.cell.utilization) {
    return t('כל השעות הפתוחות בטווח מנוצלות באותה מידה ({pct}).', { pct: formatUtilization(busiest.cell.utilization) })
  }

  const busyPart =
    busiest.tieCount > 1
      ? t('{count} שעות השבוע עמוסות ביותר במידה שווה ({pct})', { count: busiest.tieCount, pct: formatUtilization(busiest.cell.utilization) })
      : t('השעה העמוסה ביותר היא {day} {hour} ({pct})', {
          day: dayLabels[busiest.cell.dayOfWeek],
          hour: hourRangeLabel(busiest.cell.hour),
          pct: formatUtilization(busiest.cell.utilization),
        })

  const quietPart =
    quietest.tieCount > 1
      ? t('ו-{count} שעות השבוע שקטות ביותר במידה שווה ({pct})', {
          count: quietest.tieCount,
          pct: formatUtilization(quietest.cell.utilization),
        })
      : t('והשקטה ביותר היא {day} {hour} ({pct})', {
          day: dayLabels[quietest.cell.dayOfWeek],
          hour: hourRangeLabel(quietest.cell.hour),
          pct: formatUtilization(quietest.cell.utilization),
        })

  return `${busyPart}, ${quietPart}.`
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

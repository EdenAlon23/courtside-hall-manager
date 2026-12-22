import type { IsoDate } from '../models/booking'
import { addDays } from './hallTime'
import { t } from '../i18n'

export type AttendanceRangeKey = 'last30' | 'last90' | 'lastYear'

export interface AttendanceRangeOption {
  key: AttendanceRangeKey
  label: string
  from: IsoDate
  to: IsoDate
}

/**
 * The three fixed ranges of the screen (API contract's "Screen" section): the last 30 days (default), the last 90
 * days and the last year, all ending today. "Last year" is kept to 365 days (not a full calendar year back) so it
 * never exceeds the API's 366-day limit.
 */
export function attendanceRanges(today: IsoDate): AttendanceRangeOption[] {
  return [
    { key: 'last30', label: t('30 הימים האחרונים'), from: addDays(today, -29), to: today },
    { key: 'last90', label: t('90 הימים האחרונים'), from: addDays(today, -89), to: today },
    { key: 'lastYear', label: t('השנה האחרונה'), from: addDays(today, -364), to: today },
  ]
}

/** 0.625 -> "62.5%"; null (no events counted for this player) -> "–". */
export function formatGoingRate(value: number | null): string {
  return value === null ? '–' : `${(value * 100).toFixed(1)}%`
}

/** Bar width in percent, 0 when there is nothing to show yet. */
export function goingRateBarWidth(value: number | null): number {
  return value === null ? 0 : Math.round(value * 100)
}

import type { StatAverages, StatLine } from '../models/stats'
import { t } from '../i18n'

export type CountKey = Exclude<keyof StatLine, 'playerId'>

/** Labels for the box score columns. Short forms for tables, full names for screen readers and form labels. */
export const STAT_LABELS: Record<CountKey, { short: string; full: string }> = {
  minutes: { short: t('דק׳'), full: t('דקות') },
  points: { short: t('נק׳'), full: t('נקודות') },
  rebounds: { short: t('ריב׳'), full: t('ריבאונדים') },
  assists: { short: t('אס׳'), full: t('אסיסטים') },
  steals: { short: t('חט׳'), full: t('חטיפות') },
  blocks: { short: t('חס׳'), full: t('חסימות') },
  turnovers: { short: t('איב׳'), full: t('איבודים') },
  fieldGoalsMade: { short: t('קליעות'), full: t('קליעות מהשדה') },
  fieldGoalsAttempted: { short: t('ניסיונות'), full: t('ניסיונות מהשדה') },
  threePointersMade: { short: t('שלשות'), full: t('שלשות שנקלעו') },
  threePointersAttempted: { short: t('ניסיונות'), full: t('ניסיונות לשלוש') },
  freeThrowsMade: { short: t('עונשין'), full: t('זריקות עונשין שנקלעו') },
  freeThrowsAttempted: { short: t('ניסיונות'), full: t('ניסיונות עונשין') },
}

export const emptyLine = (playerId: string): StatLine => ({
  playerId,
  minutes: 0,
  points: 0,
  rebounds: 0,
  assists: 0,
  steals: 0,
  blocks: 0,
  turnovers: 0,
  fieldGoalsMade: 0,
  fieldGoalsAttempted: 0,
  threePointersMade: 0,
  threePointersAttempted: 0,
  freeThrowsMade: 0,
  freeThrowsAttempted: 0,
})

/** True when the shots were recorded; then points are derived from them (as the server checks). */
export const hasShots = (line: StatLine) => line.fieldGoalsAttempted + line.freeThrowsAttempted > 0

/** 2 per field goal, +1 more for each three, 1 per free throw. */
export const pointsFromShots = (line: StatLine) => 2 * line.fieldGoalsMade + line.threePointersMade + line.freeThrowsMade

/** Keeps points in sync with the shots whenever shots were entered. */
export const withDerivedPoints = (line: StatLine): StatLine => (hasShots(line) ? { ...line, points: pointsFromShots(line) } : line)

/** Client-side mirror of the server's rules; returns the first problem in the line's language, or null. */
export function lineProblem(line: StatLine): string | null {
  const values = Object.entries(line).filter(([key]) => key !== 'playerId') as [CountKey, number][]
  if (values.some(([, v]) => !Number.isInteger(v) || v < 0)) return t('רק מספרים שלמים, 0 ומעלה.')
  if (line.minutes > 60) return t('עד 60 דקות.')
  if (
    line.fieldGoalsMade > line.fieldGoalsAttempted ||
    line.threePointersMade > line.threePointersAttempted ||
    line.freeThrowsMade > line.freeThrowsAttempted
  )
    return t('אי אפשר לקלוע יותר מהניסיונות.')
  if (line.threePointersAttempted > line.fieldGoalsAttempted || line.threePointersMade > line.fieldGoalsMade)
    return t('שלשות נספרות גם בזריקות מהשדה.')
  return null
}

/** "47.5%" or "—" when there were no attempts. */
export const formatPct = (value: number | null) => (value === null ? '—' : `${value.toFixed(1)}%`)

export const formatAvg = (value: number) => value.toFixed(1)

/** The headline numbers shown in tiles: points, rebounds, assists, and FG%. */
export const headline = (a: StatAverages) => [
  { key: 'points', label: STAT_LABELS.points.short, value: formatAvg(a.points) },
  { key: 'rebounds', label: STAT_LABELS.rebounds.short, value: formatAvg(a.rebounds) },
  { key: 'assists', label: STAT_LABELS.assists.short, value: formatAvg(a.assists) },
  { key: 'fg', label: t('% מהשדה'), value: formatPct(a.fieldGoalPct) },
]

import type { PlayerTwin, StatAverages } from '../models/stats'
import { STAT_LABELS } from './boxScore'
import { t } from '../i18n'

export interface ComparisonRow {
  key: string
  label: string
  ours: number | null
  theirs: number | null
  /** Shared scale so both bars are comparable (the larger of the two, or 100 for percentages). */
  max: number
  isPct: boolean
}

/** Per-36-minute rate, the basis of the player comparison (null without minutes). */
export const per36 = (perGame: number, minutes: number): number | null => (minutes > 0 ? (perGame / minutes) * 36 : null)

/** Rows for the side-by-side bars: counting stats per 36 minutes (what the match uses), then shooting percentages. */
export function playerComparison(ours: StatAverages, theirs: StatAverages): ComparisonRow[] {
  const counting = (['points', 'rebounds', 'assists', 'steals', 'blocks'] as const).map((key) => {
    const a = per36(ours[key], ours.minutes)
    const b = per36(theirs[key], theirs.minutes)
    return { key, label: STAT_LABELS[key].full, ours: a, theirs: b, max: Math.max(a ?? 0, b ?? 0, 0.1), isPct: false }
  })
  const pct = [
    { key: 'fg', label: t('אחוז מהשדה'), ours: ours.fieldGoalPct, theirs: theirs.fieldGoalPct },
    { key: 'three', label: t('אחוז לשלוש'), ours: ours.threePointPct, theirs: theirs.threePointPct },
    { key: 'ft', label: t('אחוז מהעונשין'), ours: ours.freeThrowPct, theirs: theirs.freeThrowPct },
  ].map((row) => ({ ...row, max: 100, isPct: true }))
  return [...counting, ...pct]
}

/** Team rows: per-game numbers, since teams are matched on ratios and shooting, not on volume. */
export function teamComparison(ours: StatAverages, theirs: StatAverages): ComparisonRow[] {
  const counting = (['points', 'rebounds', 'assists', 'steals', 'blocks', 'turnovers'] as const).map((key) => ({
    key,
    label: STAT_LABELS[key].full,
    ours: ours[key],
    theirs: theirs[key],
    max: Math.max(ours[key], theirs[key], 0.1),
    isPct: false,
  }))
  const pct = [
    { key: 'fg', label: t('אחוז מהשדה'), ours: ours.fieldGoalPct, theirs: theirs.fieldGoalPct },
    { key: 'three', label: t('אחוז לשלוש'), ours: ours.threePointPct, theirs: theirs.threePointPct },
  ].map((row) => ({ ...row, max: 100, isPct: true }))
  return [...counting, ...pct]
}

export type PlayerSort = 'points' | 'rebounds' | 'assists' | 'similarity'

/** Players with games first, then by the chosen column (similarity = the best match's score). */
export function sortPlayers(players: PlayerTwin[], by: PlayerSort): PlayerTwin[] {
  const value = (p: PlayerTwin) => (by === 'similarity' ? (p.matches[0]?.similarity ?? -1) : p.averages[by])
  return [...players].sort(
    (a, b) => Number(b.averages.games > 0) - Number(a.averages.games > 0) || value(b) - value(a) || a.fullName.localeCompare(b.fullName),
  )
}

/** Words for a similarity score, so the number reads as something. */
export function similarityWord(similarity: number): string {
  if (similarity >= 85) return t('תאום כמעט מושלם')
  if (similarity >= 70) return t('דמיון גבוה')
  if (similarity >= 50) return t('דמיון בינוני')
  return t('דמיון חלקי')
}

/** Initials for an avatar, ignoring "(demo)" style suffixes. */
export const initialsOf = (name: string) =>
  name
    .replace(/\(.*?\)/g, '')
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((word) => word[0] ?? '')
    .join('')

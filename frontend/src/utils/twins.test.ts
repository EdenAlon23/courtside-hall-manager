import type { PlayerTwin, StatAverages } from '../models/stats'
import { initialsOf, per36, playerComparison, similarityWord, sortPlayers } from './twins'

const avg = (over: Partial<StatAverages> = {}): StatAverages => ({
  games: 4,
  minutes: 24,
  points: 12,
  rebounds: 4,
  assists: 3,
  steals: 1,
  blocks: 0.5,
  turnovers: 2,
  fieldGoalPct: 45,
  threePointPct: 33,
  freeThrowPct: 80,
  ...over,
})

const twin = (name: string, a: Partial<StatAverages>, similarity?: number): PlayerTwin => ({
  playerId: name,
  fullName: name,
  jerseyNumber: null,
  teams: [],
  averages: avg(a),
  matches:
    similarity === undefined
      ? []
      : [{ nbaId: 1, name: 'X', teamAbbreviation: 'X', teamName: 'X', position: null, similarity, stats: avg() }],
})

describe('twins', () => {
  it('scales counting stats to 36 minutes', () => {
    expect(per36(12, 24)).toBe(18)
    expect(per36(5, 0)).toBeNull()
    const rows = playerComparison(avg(), avg({ minutes: 36, points: 18 }))
    const points = rows.find((r) => r.key === 'points')!
    expect(points.ours).toBe(18)
    expect(points.theirs).toBe(18)
    expect(rows.find((r) => r.key === 'fg')!.max).toBe(100)
  })

  it('sorts players with games first, then by the column', () => {
    const sorted = sortPlayers(
      [twin('none', { games: 0, points: 0 }), twin('low', { points: 5 }, 90), twin('high', { points: 20 }, 60)],
      'points',
    )
    expect(sorted.map((p) => p.fullName)).toEqual(['high', 'low', 'none'])
    expect(sortPlayers(sorted, 'similarity')[0]!.fullName).toBe('low')
  })

  it('describes similarity and builds initials', () => {
    expect(similarityWord(90)).not.toBe(similarityWord(40))
    expect(initialsOf('Noam Levi (demo)')).toBe('NL')
  })
})

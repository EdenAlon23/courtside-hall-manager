import { emptyLine, formatPct, hasShots, lineProblem, pointsFromShots, withDerivedPoints } from './boxScore'

describe('boxScore', () => {
  it('derives points from made shots: 2 per field goal, +1 per three, 1 per free throw', () => {
    const line = {
      ...emptyLine('p'),
      fieldGoalsMade: 5,
      fieldGoalsAttempted: 10,
      threePointersMade: 2,
      threePointersAttempted: 4,
      freeThrowsMade: 3,
      freeThrowsAttempted: 4,
    }
    expect(pointsFromShots(line)).toBe(15)
    expect(withDerivedPoints({ ...line, points: 99 }).points).toBe(15)
  })

  it('keeps typed points when no shots were recorded', () => {
    const line = { ...emptyLine('p'), points: 12 }
    expect(hasShots(line)).toBe(false)
    expect(withDerivedPoints(line).points).toBe(12)
  })

  it('flags impossible lines', () => {
    expect(lineProblem({ ...emptyLine('p'), fieldGoalsMade: 3, fieldGoalsAttempted: 2 })).not.toBeNull()
    expect(lineProblem({ ...emptyLine('p'), threePointersMade: 1, threePointersAttempted: 1 })).not.toBeNull()
    expect(lineProblem({ ...emptyLine('p'), minutes: 61 })).not.toBeNull()
    expect(lineProblem({ ...emptyLine('p'), rebounds: -1 })).not.toBeNull()
    expect(lineProblem({ ...emptyLine('p'), minutes: 20, fieldGoalsMade: 2, fieldGoalsAttempted: 4 })).toBeNull()
  })

  it('formats percentages and missing values', () => {
    expect(formatPct(47.46)).toBe('47.5%')
    expect(formatPct(null)).toBe('—')
  })
})

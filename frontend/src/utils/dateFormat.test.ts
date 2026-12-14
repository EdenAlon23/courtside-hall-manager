import { formatHallDateTime } from './dateFormat'

describe('formatHallDateTime', () => {
  it('converts UTC to Jerusalem winter time (UTC+2)', () => {
    expect(formatHallDateTime('2026-12-08T18:00:00Z')).toContain('20:00')
  })

  it('converts UTC to Jerusalem summer time (UTC+3)', () => {
    expect(formatHallDateTime('2026-07-08T18:00:00Z')).toContain('21:00')
  })
})

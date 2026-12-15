import {
  addDays,
  buildDurations,
  buildStartTimes,
  dayOfWeek,
  formatDuration,
  minutesBetween,
  timeOf,
  toLocalDateTime,
  timeRange,
  todayInHall,
} from './hallTime'

describe('hallTime', () => {
  it('uses the hall calendar for "today", not the browser time zone', () => {
    // 22:30 UTC on Dec 7 is already Dec 8 in Israel (UTC+2).
    expect(todayInHall(new Date('2026-12-07T22:30:00Z'))).toBe('2026-12-08')
  })

  it('adds days across month and DST boundaries without drifting', () => {
    expect(addDays('2027-03-25', 2)).toBe('2027-03-27')
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
    expect(addDays('2026-12-01', -1)).toBe('2026-11-30')
  })

  it('finds the weekday of an ISO date', () => {
    expect(dayOfWeek('2026-12-08')).toBe('Tuesday')
  })

  it('formats and builds local wall-clock strings', () => {
    expect(timeOf('2026-12-08T20:00:00')).toBe('20:00')
    expect(toLocalDateTime('2026-12-08', '20:00:00')).toBe('2026-12-08T20:00')
    expect(minutesBetween('20:00', '22:30')).toBe(150)
  })
})

describe('slot helpers', () => {
  it('builds start times that leave room for the minimum booking', () => {
    const times = buildStartTimes('07:00:00', '09:00:00', 30, 60)
    expect(times).toEqual(['07:00', '07:30', '08:00'])
  })

  it('builds durations on the grid', () => {
    expect(buildDurations(30, 60, 120)).toEqual([60, 90, 120])
  })

  it('formats durations in Hebrew', () => {
    expect(formatDuration(120)).toBe('שעתיים')
    expect(formatDuration(90)).toBe("1:30 שע'")
  })
})

describe('timeRange', () => {
  it('isolates the range as left-to-right so Hebrew text keeps start before end', () => {
    expect(timeRange('19:00:00', '20:30')).toBe('\u206619:00–20:30\u2069')
  })
})

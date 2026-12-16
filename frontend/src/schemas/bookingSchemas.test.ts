import { bookingSchema, seriesSchema } from './bookingSchemas'

const valid = {
  courtId: 'c1',
  teamId: '',
  date: '2026-12-08',
  startTime: '20:00',
  durationMinutes: '120',
  notes: '',
  createTeamEvent: false,
  area: 'Full',
}

describe('bookingSchema', () => {
  it('accepts a valid booking and coerces the duration', () => {
    const result = bookingSchema.safeParse(valid)
    expect(result.success).toBe(true)
    expect(result.data?.durationMinutes).toBe(120)
  })

  it('requires a court and a sane duration', () => {
    expect(bookingSchema.safeParse({ ...valid, courtId: '' }).success).toBe(false)
    expect(bookingSchema.safeParse({ ...valid, durationMinutes: '600' }).success).toBe(false)
  })
})

describe('seriesSchema', () => {
  it('rejects an end date before the start date', () => {
    const result = seriesSchema.safeParse({
      courtId: 'c1',
      teamId: '',
      startTime: '19:00',
      durationMinutes: 90,
      fromDate: '2027-01-10',
      toDate: '2027-01-01',
      notes: '',
    })
    expect(result.success).toBe(false)
  })
})

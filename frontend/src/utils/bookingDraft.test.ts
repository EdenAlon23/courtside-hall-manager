import { draftFromLink, hasBookingParams, readBookingLink, selectionPath, withoutBookingParams } from './bookingDraft'
import { returnPath } from './returnPath'

const day = {
  date: '2027-01-05',
  slotMinutes: 60,
  minBookingMinutes: 60,
  courts: ['c1', 'c2'].map((courtId) => ({
    courtId,
    courtName: courtId,
    allowsHalfBooking: courtId === 'c1',
    slots: [18, 19, 20].map((hour) => {
      const isFree = courtId === 'c2' || hour > 18
      return { startLocal: `2027-01-05T${hour}:00:00`, endLocal: `2027-01-05T${hour + 1}:00:00`, isAvailable: isFree, halfAAvailable: isFree, halfBAvailable: isFree }
    }),
  })),
}

describe('a booking in the address', () => {
  it('survives the way there and back', () => {
    const path = selectionPath({ courtId: 'c1', courtName: 'x', date: '2027-01-05', startTime: '19:00', minutes: 120, area: 'HalfA' })
    const params = new URL(path, 'https://x.test').searchParams
    expect([params.get('court'), params.get('date')]).toEqual(['c1', '2027-01-05'])
    expect(readBookingLink(params)).toEqual({ book: '19:00', minutes: 120, area: 'HalfA' })
    expect(withoutBookingParams(params).toString()).toBe('court=c1&date=2027-01-05')
  })

  it.each(['book=25:00', 'book=', 'minutes=60', 'book=18:00:00'])('opens nothing for %s', (query) => {
    const params = new URLSearchParams(query)
    expect(readBookingLink(params)).toBeNull()
    expect(hasBookingParams(params)).toBe(true)
  })

  it.each(['minutes=-5&area=full', 'minutes=9999', 'minutes=0', 'area=<b>'])('drops unusable details (%s)', (query) => {
    expect(readBookingLink(new URLSearchParams(`book=18:00&${query}`))).toEqual({ book: '18:00', minutes: null, area: null })
  })

  it('fills in what the link leaves out from the day itself', () => {
    const link = { book: '18:00', minutes: null, area: null }
    expect(draftFromLink(day, link, 'gone')).toMatchObject({ courtId: 'c2', startTime: '18:00', durationMinutes: 120, area: 'Full' })
    expect(draftFromLink(day, { ...link, minutes: 90 }, 'c2')).toMatchObject({ durationMinutes: 120 })
    expect(draftFromLink(day, { ...link, area: 'HalfA' }, 'c2')).toMatchObject({ area: 'Full' })
    expect(draftFromLink(day, { ...link, book: '18:15' }, 'c2')).toBeNull()
  })
})

describe('returnPath', () => {
  it.each([
    [{ from: '/calendar?book=new' }, '/calendar?book=new'],
    [{ from: 'https://evil.test' }, '/'],
    [{ from: '//evil.test' }, '/'],
    [{ from: '/\\evil.test' }, '/'],
    [{ from: '/\t/evil.test' }, '/'],
    [{ from: 5 }, '/'],
    [null, '/'],
  ])('%j', (state, expected) => expect(returnPath(state)).toBe(expected))
})

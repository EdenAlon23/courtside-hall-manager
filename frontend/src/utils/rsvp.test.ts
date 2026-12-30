import { makeEvent, makeHome } from '../test/fixtures'
import { otherEventsAwaiting } from './home'
import { withMyHomeRsvp, withMyRsvp } from './rsvp'

describe('withMyRsvp', () => {
  it('moves the count from the old answer to the new one', () => {
    const event = makeEvent({ myRsvp: 'Going', goingCount: 3, maybeCount: 1 })
    expect(withMyRsvp(event, 'Maybe')).toMatchObject({ myRsvp: 'Maybe', goingCount: 2, maybeCount: 2 })
    expect(withMyRsvp(event, null)).toMatchObject({ myRsvp: null, goingCount: 2 })
    expect(withMyRsvp(event, 'Going')).toBe(event)
  })
})

describe('withMyHomeRsvp', () => {
  const now = Date.now()

  it('keeps the number of other waiting events steady when the next one is answered, and undoes it', () => {
    const home = makeHome({ nextEvent: makeEvent(), eventsAwaitingMyAnswer: 3 })
    const answered = withMyHomeRsvp(home, 'e1', 'Going', now)
    expect(answered.eventsAwaitingMyAnswer).toBe(2)
    expect([otherEventsAwaiting(home, now), otherEventsAwaiting(answered, now)]).toEqual([2, 2])
    expect(withMyHomeRsvp(answered, 'e1', null, now)).toEqual(home)
  })

  it('does not count an event that starts after the 7 days the server counts', () => {
    const later = makeEvent({ startUtc: new Date(now + 10 * 24 * 3_600_000).toISOString() })
    const home = makeHome({ nextEvent: later, eventsAwaitingMyAnswer: 0 })
    expect(withMyHomeRsvp(home, 'e1', 'Going', now).eventsAwaitingMyAnswer).toBe(0)
  })

  it('leaves the summary alone when another event is answered', () => {
    const home = makeHome({ nextEvent: makeEvent(), eventsAwaitingMyAnswer: 2 })
    expect(withMyHomeRsvp(home, 'other', 'Going', now)).toBe(home)
  })
})

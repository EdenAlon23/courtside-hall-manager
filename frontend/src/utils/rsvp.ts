import type { HomeSummary } from '../models/home'
import type { RsvpStatus, TeamEvent } from '../models/team'

const COUNT_KEY = { Going: 'goingCount', NotGoing: 'notGoingCount', Maybe: 'maybeCount' } as const
const WEEK_MS = 7 * 24 * 3_600_000

/** The event as it looks once the caller's answer is `status`: the answer and the counts change together. */
export function withMyRsvp(event: TeamEvent, status: RsvpStatus | null): TeamEvent {
  if (event.myRsvp === status) return event
  const next = { ...event, myRsvp: status }
  if (event.myRsvp) next[COUNT_KEY[event.myRsvp]] = Math.max(0, next[COUNT_KEY[event.myRsvp]] - 1)
  if (status) next[COUNT_KEY[status]] += 1
  return next
}

/** True when the event is one of those `eventsAwaitingMyAnswer` counts: unanswered and starting in the next 7 days. */
export function isAwaitingAnswer(event: TeamEvent, now: number): boolean {
  const start = Date.parse(event.startUtc)
  return event.myRsvp === null && !event.isCancelled && start > now && start <= now + WEEK_MS
}

/** The home summary once the caller's answer to `eventId` is `status`, including the number still waiting. */
export function withMyHomeRsvp(home: HomeSummary, eventId: string, status: RsvpStatus | null, now: number): HomeSummary {
  if (home.nextEvent?.id !== eventId) return home
  const nextEvent = withMyRsvp(home.nextEvent, status)
  const change = Number(isAwaitingAnswer(nextEvent, now)) - Number(isAwaitingAnswer(home.nextEvent, now))
  return { ...home, nextEvent, eventsAwaitingMyAnswer: Math.max(0, home.eventsAwaitingMyAnswer + change) }
}

import { useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query'
import type { HomeSummary } from '../models/home'
import type { RsvpStatus, TeamEvent } from '../models/team'
import { eventService } from '../services/teamService'
import { withMyHomeRsvp, withMyRsvp } from '../utils/rsvp'
import { EVENTS_ROOT, HOME_ROOT, RSVP_REPORT_ROOT } from './queryKeys'

const RSVP = ['rsvp'] as const
const MY_EVENTS = [...EVENTS_ROOT, 'mine'] as const

interface RsvpVariables {
  /** The event as the player saw it: its start time is sent along, so an answer never lands on a moved event. */
  event: TeamEvent
  status: RsvpStatus
}

/**
 * Per event with an answer on its way: the last answer the server is known to have. Every refused answer goes back to it, so two
 * refusals in a row do not end on the first refused one. Kept per client and not per component, as an answer can outlive its page.
 */
const confirmedAnswers = new WeakMap<QueryClient, Map<string, RsvpStatus | null>>()

function confirmedFor(client: QueryClient): Map<string, RsvpStatus | null> {
  let answers = confirmedAnswers.get(client)
  if (!answers) confirmedAnswers.set(client, (answers = new Map()))
  return answers
}

function cachedAnswer(client: QueryClient, eventId: string): RsvpStatus | null | undefined {
  const lists = client.getQueriesData<TeamEvent[]>({ queryKey: MY_EVENTS }).flatMap(([, events]) => events ?? [])
  const homes = client.getQueriesData<HomeSummary>({ queryKey: HOME_ROOT }).flatMap(([, home]) => home?.nextEvent ?? [])
  return [...homes, ...lists].find((event) => event.id === eventId)?.myRsvp
}

function showAnswer(client: QueryClient, eventId: string, status: RsvpStatus | null): void {
  const now = Date.now()
  client.setQueriesData<TeamEvent[]>({ queryKey: MY_EVENTS }, (events) =>
    events?.map((event) => (event.id === eventId ? withMyRsvp(event, status) : event)),
  )
  client.setQueriesData<HomeSummary>({ queryKey: HOME_ROOT }, (home) => home && withMyHomeRsvp(home, eventId, status, now))
}

/** Answers still on their way, including the one whose callback is running. */
const pendingAnswers = (client: QueryClient, eventId?: string): number =>
  client.isMutating({
    mutationKey: RSVP,
    predicate: (mutation) => eventId === undefined || (mutation.state.variables as RsvpVariables | undefined)?.event.id === eventId,
  })

/**
 * Answers an event optimistically: the choice shows at once and rolls back if the server refuses. The buttons are never disabled
 * meanwhile (that would drop keyboard focus); answers are sent one at a time, so the last press wins.
 */
export function useRsvp() {
  const client = useQueryClient()
  return useMutation({
    scope: { id: 'rsvp' },
    mutationKey: RSVP,
    mutationFn: ({ event, status }: RsvpVariables) => eventService.rsvp(event.id, status, event.startUtc),
    onMutate: async ({ event, status }) => {
      // A refetch already on its way would bring the old answer back over the new one.
      await Promise.all([client.cancelQueries({ queryKey: EVENTS_ROOT }), client.cancelQueries({ queryKey: HOME_ROOT })])
      const confirmed = confirmedFor(client)
      if (!confirmed.has(event.id)) confirmed.set(event.id, cachedAnswer(client, event.id) ?? null)
      showAnswer(client, event.id, status)
    },
    onSuccess: (_saved, { event, status }) => {
      confirmedFor(client).set(event.id, status)
    },
    onError: (_error, { event }) => {
      // A newer answer to the same event stays on the screen; it has its own result coming.
      if (pendingAnswers(client, event.id) === 1) showAnswer(client, event.id, confirmedFor(client).get(event.id) ?? null)
    },
    onSettled: (_saved, _error, { event }) => {
      if (pendingAnswers(client, event.id) === 1) confirmedFor(client).delete(event.id)
      // While another answer is on its way, a refetch would briefly show the server's older state.
      if (pendingAnswers(client) > 1) return
      return Promise.all([EVENTS_ROOT, HOME_ROOT, RSVP_REPORT_ROOT].map((queryKey) => client.invalidateQueries({ queryKey })))
    },
  })
}

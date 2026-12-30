import { useMutation, useQueryClient, type QueryClient } from '@tanstack/react-query'
import type { HomeSummary } from '../models/home'
import type { RsvpStatus, TeamEvent } from '../models/team'
import { eventService } from '../services/teamService'
import { withMyHomeRsvp, withMyRsvp } from '../utils/rsvp'
import { EVENTS_ROOT, HOME_ROOT, RSVP_REPORT_ROOT } from './queryKeys'

const MY_EVENTS = [...EVENTS_ROOT, 'mine'] as const

interface RsvpVariables {
  eventId: string
  status: RsvpStatus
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

/**
 * Answers an event optimistically: the choice shows at once and rolls back if the server refuses. The buttons are never disabled
 * meanwhile (that would drop keyboard focus); answers are sent one at a time, so the last press wins.
 */
export function useRsvp() {
  const client = useQueryClient()
  return useMutation({
    scope: { id: 'rsvp' },
    mutationFn: ({ eventId, status }: RsvpVariables) => eventService.rsvp(eventId, status),
    onMutate: async ({ eventId, status }) => {
      // A refetch already on its way would bring the old answer back over the new one.
      await Promise.all([client.cancelQueries({ queryKey: EVENTS_ROOT }), client.cancelQueries({ queryKey: HOME_ROOT })])
      const previous = cachedAnswer(client, eventId)
      showAnswer(client, eventId, status)
      return { previous }
    },
    onError: (_error, { eventId, status }, context) => {
      // Only undo what this answer changed: a newer press on the same event stays.
      if (context?.previous !== undefined && cachedAnswer(client, eventId) === status) showAnswer(client, eventId, context.previous)
    },
    onSettled: () => {
      // While another answer is on its way, a refetch would briefly show the server's older state.
      if (client.isMutating({ predicate: (mutation) => mutation.options.scope?.id === 'rsvp' }) > 1) return
      return Promise.all([EVENTS_ROOT, HOME_ROOT, RSVP_REPORT_ROOT].map((queryKey) => client.invalidateQueries({ queryKey })))
    },
  })
}

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type {
  AddPlayerRequest,
  RsvpStatus,
  SendMessageRequest,
  UpdateMembershipRequest,
  UpdatePlayerRequest,
  UpsertTeamEventRequest,
  UpsertTeamRequest,
} from '../models/team'
import type { IsoDate } from '../models/booking'
import { eventService, messageService, teamService } from '../services/teamService'

/**
 * Query keys are grouped by what a write invalidates:
 * - ['teams', ...]   team list, details, rosters (player counts change with the roster)
 * - ['events', ...]  every event list (team tab, "my schedule") and RSVP tables
 * - ['messages', ...] message history, delivery reports and the inbox
 */
const TEAMS = ['teams'] as const
const EVENTS = ['events'] as const
const MESSAGES = ['messages'] as const
/** The RSVP report (`useRsvpReport`'s query key starts with this prefix), refreshed by anything that can change an
 * answer: saving or cancelling an event changes its `eventCount`, and an RSVP changes `going`/`notGoing`/`maybe`/`noAnswer`. */
const RSVP_REPORT = [...TEAMS, 'rsvp-report'] as const

export const useTeamList = () => useQuery({ queryKey: [...TEAMS, 'details'], queryFn: teamService.list })

export const useTeam = (id: string) => useQuery({ queryKey: [...TEAMS, 'one', id], queryFn: () => teamService.get(id) })

// One object URL per downloaded image Blob, made on first use. Team images are few and small (<= 512px), and the query
// cache keeps one Blob per team version, so this stays tiny; it avoids revoking a URL that a remounted <img> still shows.
const objectUrls = new WeakMap<Blob, string>()
function objectUrlFor(blob: Blob): string {
  let url = objectUrls.get(blob)
  if (!url) {
    url = URL.createObjectURL(blob)
    objectUrls.set(blob, url)
  }
  return url
}

/** The team image as an object URL; cached per version, so a new upload is fetched once and old URLs are released. */
export function useTeamImage(teamId: string, version: string | null | undefined) {
  const query = useQuery({
    queryKey: [...TEAMS, 'image', teamId, version],
    queryFn: () => teamService.image(teamId, version ?? ''),
    enabled: Boolean(version),
    staleTime: Infinity,
    gcTime: 10 * 60_000,
  })
  const url = query.data ? objectUrlFor(query.data) : null
  return version ? url : null
}

export function useSetTeamImage(teamId: string) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: (image: Blob) => teamService.setImage(teamId, image),
    onSuccess: () => client.invalidateQueries({ queryKey: TEAMS }),
  })
}

export function useDeleteTeamImage(teamId: string) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: () => teamService.deleteImage(teamId),
    onSuccess: () => client.invalidateQueries({ queryKey: TEAMS }),
  })
}

export const useCoaches = (enabled: boolean) =>
  useQuery({ queryKey: [...TEAMS, 'coaches'], queryFn: teamService.coaches, enabled, staleTime: 5 * 60_000 })

export const useRoster = (teamId: string, enabled = true) =>
  useQuery({ queryKey: [...TEAMS, 'roster', teamId], queryFn: () => teamService.roster(teamId), enabled })

export const useRsvpReport = (teamId: string, from: IsoDate, to: IsoDate, enabled = true) =>
  useQuery({ queryKey: [...TEAMS, 'rsvp-report', teamId, from, to], queryFn: () => teamService.rsvpReport(teamId, from, to), enabled })

export const useTeamEvents = (teamId: string, fromUtc: string, toUtc: string) =>
  useQuery({ queryKey: [...EVENTS, 'team', teamId, fromUtc, toUtc], queryFn: () => eventService.forTeam(teamId, fromUtc, toUtc) })

export const useMyEvents = (fromUtc: string, toUtc: string) =>
  useQuery({ queryKey: [...EVENTS, 'mine', fromUtc, toUtc], queryFn: () => eventService.mine(fromUtc, toUtc) })

export const useEventRsvps = (eventId: string | null) =>
  useQuery({ queryKey: [...EVENTS, 'rsvps', eventId], queryFn: () => eventService.rsvps(eventId ?? ''), enabled: eventId !== null })

export const useTeamMessages = (teamId: string) =>
  useQuery({ queryKey: [...MESSAGES, 'team', teamId], queryFn: () => messageService.list(teamId) })

/** Delivery runs in the background outbox, so the report polls every few seconds until nothing is queued. */
export const useMessageRecipients = (messageId: string | null) =>
  useQuery({
    queryKey: [...MESSAGES, 'recipients', messageId],
    queryFn: () => messageService.recipients(messageId ?? ''),
    enabled: messageId !== null,
    refetchInterval: (query) => (query.state.data?.some((r) => r.status === 'Queued' || r.status === 'Sending') ? 3000 : false),
  })

export const useInbox = () => useQuery({ queryKey: [...MESSAGES, 'inbox'], queryFn: messageService.inbox, refetchInterval: 60_000 })

function useInvalidating<TVariables, TResult>(
  roots: readonly (readonly string[])[],
  mutationFn: (variables: TVariables) => Promise<TResult>,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: () => Promise.all(roots.map((queryKey) => queryClient.invalidateQueries({ queryKey }))),
  })
}

export const useSaveTeam = () =>
  useInvalidating([TEAMS, ['bookings']], ({ id, request }: { id: string | null; request: UpsertTeamRequest }) =>
    id ? teamService.update(id, request) : teamService.create(request),
  )

export const useAddPlayer = () =>
  useInvalidating([TEAMS, EVENTS], ({ teamId, request }: { teamId: string; request: AddPlayerRequest }) =>
    teamService.addPlayer(teamId, request),
  )

export const useUpdatePlayer = () =>
  useInvalidating(
    [TEAMS],
    ({
      teamId,
      playerId,
      details,
      membership,
    }: {
      teamId: string
      playerId: string
      details: UpdatePlayerRequest
      membership: UpdateMembershipRequest
    }) => teamService.updatePlayer(teamId, playerId, details).then(() => teamService.updateMembership(teamId, playerId, membership)),
  )

export const useRemovePlayer = () =>
  useInvalidating([TEAMS, EVENTS], ({ teamId, playerId }: { teamId: string; playerId: string }) =>
    teamService.removePlayer(teamId, playerId),
  )

/**
 * Runs one dry-run or save call. The roster and player counts are only invalidated when the server actually saved
 * (rule: all-or-nothing), so a dry run or a rejected save never triggers a pointless refetch.
 */
export function useImportRoster() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      teamId,
      file,
      privacyNoticeGiven,
      dryRun,
    }: {
      teamId: string
      file: File
      privacyNoticeGiven: boolean
      dryRun: boolean
    }) => teamService.importRoster(teamId, file, privacyNoticeGiven, dryRun),
    onSuccess: (result) =>
      result.saved ? Promise.all([TEAMS, EVENTS].map((queryKey) => queryClient.invalidateQueries({ queryKey }))) : undefined,
  })
}

export const useSaveEvent = () =>
  useInvalidating(
    [EVENTS, RSVP_REPORT],
    ({ teamId, eventId, request }: { teamId: string; eventId: string | null; request: UpsertTeamEventRequest }) =>
      eventId ? eventService.update(eventId, request) : eventService.create(teamId, request),
  )

export const useCancelEvent = () => useInvalidating([EVENTS, RSVP_REPORT], (eventId: string) => eventService.cancel(eventId))

export const useRsvp = () =>
  useInvalidating([EVENTS, RSVP_REPORT], ({ eventId, status }: { eventId: string; status: RsvpStatus }) =>
    eventService.rsvp(eventId, status),
  )

export const useSendMessage = () => useInvalidating([MESSAGES], (request: SendMessageRequest) => messageService.send(request))

export const useMarkRead = () => useInvalidating([MESSAGES], (id: string) => messageService.markRead(id))

import type {
  AddPlayerRequest,
  CoachOption,
  EventRsvpRow,
  InboxItem,
  Message,
  MessageRecipient,
  RosterEntry,
  RsvpStatus,
  SendMessageRequest,
  TeamDetails,
  TeamEvent,
  UpdateMembershipRequest,
  UpdatePlayerRequest,
  UpsertTeamEventRequest,
  UpsertTeamRequest,
} from '../models/team'
import type { ImportResult } from '../models/rosterImport'
import type { IsoDate } from '../models/booking'
import type { RsvpReport } from '../models/attendanceReport'
import { apiRequest } from './apiClient'

const team = (id: string) => `/teams/${encodeURIComponent(id)}`
const player = (teamId: string, playerId: string) => `${team(teamId)}/players/${encodeURIComponent(playerId)}`
const event = (id: string) => `/events/${encodeURIComponent(id)}`
const range = (fromUtc: string, toUtc: string) => `from=${encodeURIComponent(fromUtc)}&to=${encodeURIComponent(toUtc)}`

export const teamService = {
  list: () => apiRequest<TeamDetails[]>('GET', '/teams/details'),
  get: (id: string) => apiRequest<TeamDetails>('GET', team(id)),
  create: (request: UpsertTeamRequest) => apiRequest<TeamDetails>('POST', '/teams', { body: request }),
  update: (id: string, request: UpsertTeamRequest) => apiRequest<TeamDetails>('PUT', team(id), { body: request }),
  coaches: () => apiRequest<CoachOption[]>('GET', '/teams/coaches'),
  image: (id: string, version: string) => apiRequest<Blob>('GET', `${team(id)}/image?v=${encodeURIComponent(version)}`, { asBlob: true }),
  setImage: (id: string, image: Blob) => {
    const form = new FormData()
    form.append('file', image, 'team-image')
    return apiRequest<{ imageUpdatedAt: string }>('PUT', `${team(id)}/image`, { body: form })
  },
  deleteImage: (id: string) => apiRequest<void>('DELETE', `${team(id)}/image`),

  roster: (teamId: string) => apiRequest<RosterEntry[]>('GET', `${team(teamId)}/players`),
  addPlayer: (teamId: string, request: AddPlayerRequest) => apiRequest<RosterEntry>('POST', `${team(teamId)}/players`, { body: request }),
  updatePlayer: (teamId: string, playerId: string, request: UpdatePlayerRequest) =>
    apiRequest<RosterEntry>('PUT', player(teamId, playerId), { body: request }),
  updateMembership: (teamId: string, playerId: string, request: UpdateMembershipRequest) =>
    apiRequest<RosterEntry>('PATCH', `${player(teamId, playerId)}/membership`, { body: request }),
  removePlayer: (teamId: string, playerId: string) => apiRequest<void>('DELETE', player(teamId, playerId)),

  /** `dryRun` checks the file and saves nothing; `privacyNoticeGiven` is only enforced by the server when `dryRun` is false. */
  importRoster: (teamId: string, file: File, privacyNoticeGiven: boolean, dryRun: boolean) => {
    const form = new FormData()
    form.append('file', file)
    form.append('privacyNoticeGiven', String(privacyNoticeGiven))
    return apiRequest<ImportResult>('POST', `${team(teamId)}/players/import?dryRun=${dryRun}`, { body: form })
  },

  /** GET /teams/{id}/rsvp-report: who tends to come, over a date range. Both days are hall-local and inclusive. */
  rsvpReport: (teamId: string, from: IsoDate, to: IsoDate) =>
    apiRequest<RsvpReport>('GET', `${team(teamId)}/rsvp-report?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`),
}

export const eventService = {
  forTeam: (teamId: string, fromUtc: string, toUtc: string) =>
    apiRequest<TeamEvent[]>('GET', `${team(teamId)}/events?${range(fromUtc, toUtc)}`),
  mine: (fromUtc: string, toUtc: string) => apiRequest<TeamEvent[]>('GET', `/events/mine?${range(fromUtc, toUtc)}`),
  create: (teamId: string, request: UpsertTeamEventRequest) => apiRequest<TeamEvent>('POST', `${team(teamId)}/events`, { body: request }),
  update: (id: string, request: UpsertTeamEventRequest) => apiRequest<TeamEvent>('PUT', event(id), { body: request }),
  cancel: (id: string) => apiRequest<TeamEvent>('POST', `${event(id)}/cancel`),
  /** `startUtc` is the start the player saw: the server refuses (409) if the event has moved since. */
  rsvp: (id: string, status: RsvpStatus, startUtc: string) =>
    apiRequest<TeamEvent>('PUT', `${event(id)}/rsvp`, { body: { status, startUtc } }),
  rsvps: (id: string) => apiRequest<EventRsvpRow[]>('GET', `${event(id)}/rsvps`),
}

export const messageService = {
  send: (request: SendMessageRequest) => apiRequest<Message>('POST', '/messages', { body: request }),
  list: (teamId: string) => apiRequest<Message[]>('GET', `/messages?teamId=${encodeURIComponent(teamId)}`),
  recipients: (id: string) => apiRequest<MessageRecipient[]>('GET', `/messages/${encodeURIComponent(id)}/recipients`),
  inbox: () => apiRequest<InboxItem[]>('GET', '/me/inbox'),
  markRead: (id: string) => apiRequest<void>('POST', `/me/inbox/${encodeURIComponent(id)}/read`),
}

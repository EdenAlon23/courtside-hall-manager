import type { LocalDateTime } from './booking'

/** Mirrors Courtside.Core.Enums.MemberRole. */
export type MemberRole = 'Player' | 'Captain'

/** Mirrors Courtside.Core.Enums.TeamEventType. */
export type TeamEventType = 'Practice' | 'Game' | 'Other'

/** Mirrors Courtside.Core.Enums.RsvpStatus. */
export type RsvpStatus = 'Going' | 'NotGoing' | 'Maybe'

/** Mirrors Courtside.Core.Enums.NotificationChannel. */
export type NotificationChannel = 'InApp' | 'Sms' | 'WhatsApp' | 'Email'

/** Mirrors Courtside.Core.Enums.DeliveryStatus. */
export type DeliveryStatus = 'Queued' | 'Sending' | 'Sent' | 'Delivered' | 'Failed' | 'Skipped'

/** Mirrors TeamDetailsDto. */
export interface TeamDetails {
  id: string
  name: string
  ageGroup: string | null
  color: string
  isActive: boolean
  coachUserId: string
  coachName: string
  playerCount: number
  canManage: boolean
  /** When the team image last changed (ISO); null when the team has no image. */
  imageUpdatedAt?: string | null
}

export interface UpsertTeamRequest {
  name: string
  ageGroup: string | null
  color: string
  isActive: boolean
  coachUserId: string | null
}

export interface CoachOption {
  id: string
  fullName: string
}

/** Mirrors RosterEntryDto: a player as seen inside one team. */
export interface RosterEntry {
  playerId: string
  fullName: string
  phoneE164: string
  email: string | null
  jerseyNumber: number | null
  role: MemberRole
  consentMessaging: boolean
  hasAppAccount: boolean
  guardianName: string | null
  guardianPhoneE164: string | null
  birthDate: string | null
  otherTeams: string[]
}

export interface PlayerDetails {
  fullName: string
  phone: string
  email: string | null
  birthDate: string | null
  guardianName: string | null
  guardianPhone: string | null
  consentMessaging: boolean
}

export interface AddPlayerRequest extends Partial<PlayerDetails> {
  playerId?: string
  jerseyNumber: number | null
  role: MemberRole
}

export type UpdatePlayerRequest = PlayerDetails

export interface UpdateMembershipRequest {
  jerseyNumber: number | null
  role: MemberRole
}

/** Mirrors TeamEventDto. */
export interface TeamEvent {
  id: string
  teamId: string
  teamName: string
  teamColor: string
  bookingId: string | null
  type: TeamEventType
  title: string
  startUtc: string
  endUtc: string
  startLocal: LocalDateTime
  endLocal: LocalDateTime
  location: string | null
  isCancelled: boolean
  goingCount: number
  notGoingCount: number
  maybeCount: number
  rosterCount: number
  myRsvp: RsvpStatus | null
}

export interface UpsertTeamEventRequest {
  type: TeamEventType
  title: string
  startLocal: LocalDateTime
  durationMinutes: number
  location: string | null
}

export interface EventRsvpRow {
  playerId: string
  fullName: string
  status: RsvpStatus | null
  respondedAt: string | null
}

export interface SendMessageRequest {
  teamId: string | null
  playerIds: string[] | null
  subject: string | null
  body: string
  channels: NotificationChannel[]
  isAiAssisted: boolean
}

export interface DeliverySummary {
  queued: number
  sent: number
  delivered: number
  failed: number
  skipped: number
}

export interface Message {
  id: string
  teamId: string | null
  teamName: string | null
  senderName: string
  subject: string | null
  body: string
  isAiAssisted: boolean
  createdAt: string
  recipientCount: number
  delivery: DeliverySummary
}

export interface MessageRecipient {
  id: string
  playerId: string
  playerName: string
  channel: NotificationChannel
  destination: string | null
  status: DeliveryStatus
  attempts: number
  error: string | null
  sentAt: string | null
  readAt: string | null
}

export interface InboxItem {
  id: string
  messageId: string
  teamName: string | null
  senderName: string
  subject: string | null
  body: string
  createdAt: string
  isRead: boolean
}

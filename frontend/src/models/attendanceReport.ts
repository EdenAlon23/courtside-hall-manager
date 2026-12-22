import type { IsoDate } from './booking'

/**
 * One player's RSVP record over the report range (docs/api-contracts/attendance-report.md).
 * `eventCount` only counts events that started after the player joined the team.
 * `goingRate` and `answerRate` are null when `eventCount` is 0.
 */
export interface RsvpReportPlayer {
  playerId: string
  fullName: string
  jerseyNumber: number | null
  hasAppAccount: boolean
  eventCount: number
  going: number
  notGoing: number
  maybe: number
  noAnswer: number
  goingRate: number | null
  answerRate: number | null
}

/** Mirrors the response of GET /api/v1/teams/{id}/rsvp-report. `players` holds everyone on the team today. */
export interface RsvpReport {
  teamId: string
  from: IsoDate
  to: IsoDate
  eventCount: number
  players: RsvpReportPlayer[]
}

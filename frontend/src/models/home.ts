import type { Booking, IsoDate } from './booking'
import type { TeamEvent } from './team'

/** The `coach` part of GET /me/home: null unless the caller is a coach. */
export interface CoachHome {
  teamCount: number
  upcomingBookings: number
  missingAnswers: number
}

/** The `admin` part of GET /me/home: null unless the caller is an admin. Utilizations are fractions (0.21 = 21%). */
export interface AdminHome {
  pendingApprovals: number
  outstandingTotal: number
  outstandingCount: number
  todayUtilization: number
  weekUtilization: number
}

/** Mirrors the response of GET /me/home (docs/api-contracts/home-summary.md). */
export interface HomeSummary {
  date: IsoDate
  unreadMessages: number
  nextEvent: TeamEvent | null
  eventsAwaitingMyAnswer: number
  todayBookings: Booking[]
  coach: CoachHome | null
  admin: AdminHome | null
}

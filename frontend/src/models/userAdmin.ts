import type { UserRole } from './auth'

/** The player card an account is connected to (story A4). Mirrors the `player` field of Courtside.Core.Dtos.AdminUserDto. */
export interface ConnectedPlayer {
  playerId: string
  fullName: string
  teamNames: string[]
}

/**
 * Mirrors Courtside.Core.Dtos.AdminUserDto (GET /users, PATCH .../role, PATCH .../status, PUT .../player).
 * `isSharedDemo` and `player` are optional: an older, not-yet-updated server's response won't have them, so the UI
 * must treat their absence the same as `false` / `null` rather than throwing.
 */
export interface AdminUser {
  id: string
  fullName: string
  email: string
  phone: string | null
  role: UserRole
  isActive: boolean
  isSharedDemo?: boolean
  player?: ConnectedPlayer | null
}

/** Mirrors the paged response of GET /users: `{ items, page, pageSize, totalCount }`. */
export interface AdminUserPage {
  items: AdminUser[]
  page: number
  pageSize: number
  totalCount: number
}

/** Mirrors Courtside.Core.Dtos.PlayerCandidateDto (GET /users/{id}/player-candidates). */
export interface PlayerCandidate {
  playerId: string
  fullName: string
  /** Already masked by the server, the same way as in the message delivery report. */
  phoneMasked: string
  teamNames: string[]
  /** The card's phone matches the account's; those are listed first. */
  phoneMatches: boolean
}

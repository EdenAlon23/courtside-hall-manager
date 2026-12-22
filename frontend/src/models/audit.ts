/** Mirrors Courtside.Core.Dtos.AuditEntryDto. */
export interface AuditEntry {
  id: number
  occurredAt: string
  userId: string | null
  /** The actor's current name; null for anonymous requests and background jobs. */
  userName: string | null
  action: string
  entityType: string
  entityId: string | null
  ipAddress: string | null
  /** Small JSON object with extra facts (counts, the new role). */
  details: string | null
}

export interface AuditPage {
  items: AuditEntry[]
  page: number
  pageSize: number
  totalCount: number
}

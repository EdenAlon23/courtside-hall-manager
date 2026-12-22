import type { AuditPage } from '../models/audit'
import { apiRequest } from './apiClient'

export const auditService = {
  /** Newest first. `action` matches by prefix, e.g. "player" finds player.added and player.deleted. */
  search: (action: string, page: number) =>
    apiRequest<AuditPage>('GET', `/audit?page=${page}&pageSize=50${action ? `&action=${encodeURIComponent(action)}` : ''}`),
}

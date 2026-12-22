import type { UserRole } from '../models/auth'
import type { AdminUser, AdminUserPage, PlayerCandidate } from '../models/userAdmin'
import { apiRequest } from './apiClient'

const byId = (id: string) => `/users/${encodeURIComponent(id)}`

/** Admin-only user administration (story A2) and player-card connection (story A4). See docs/api-contracts/user-administration.md. */
export const userAdminService = {
  list: (search: string, page: number, pageSize = 20) =>
    apiRequest<AdminUserPage>('GET', `/users?search=${encodeURIComponent(search)}&page=${page}&pageSize=${pageSize}`),
  setRole: (id: string, role: UserRole) => apiRequest<AdminUser>('PATCH', `${byId(id)}/role`, { body: { role } }),
  setActive: (id: string, isActive: boolean) => apiRequest<AdminUser>('PATCH', `${byId(id)}/status`, { body: { isActive } }),
  playerCandidates: (id: string, search: string) =>
    apiRequest<PlayerCandidate[]>('GET', `${byId(id)}/player-candidates?search=${encodeURIComponent(search)}`),
  connectPlayer: (id: string, playerId: string) => apiRequest<AdminUser>('PUT', `${byId(id)}/player`, { body: { playerId } }),
  disconnectPlayer: (id: string) => apiRequest<void>('DELETE', `${byId(id)}/player`),
}

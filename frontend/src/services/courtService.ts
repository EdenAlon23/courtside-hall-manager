import type { Court, HallSettings, UpsertCourtRequest } from '../models/court'
import { apiRequest } from './apiClient'

export const courtService = {
  list: (includeInactive = false) => apiRequest<Court[]>('GET', `/courts?includeInactive=${includeInactive}`),
  create: (request: UpsertCourtRequest) => apiRequest<Court>('POST', '/courts', { body: request }),
  update: (id: string, request: UpsertCourtRequest) => apiRequest<Court>('PUT', `/courts/${encodeURIComponent(id)}`, { body: request }),
  remove: (id: string) => apiRequest<void>('DELETE', `/courts/${encodeURIComponent(id)}`),
  getSettings: () => apiRequest<HallSettings>('GET', '/hall-settings'),
}

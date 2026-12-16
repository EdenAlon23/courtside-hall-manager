import type { Court, HallSettings, Holiday, UpdateHallSettingsRequest, UpsertCourtRequest } from '../models/court'
import { apiRequest } from './apiClient'

export const courtService = {
  list: (includeInactive = false) => apiRequest<Court[]>('GET', `/courts?includeInactive=${includeInactive}`),
  create: (request: UpsertCourtRequest) => apiRequest<Court>('POST', '/courts', { body: request }),
  update: (id: string, request: UpsertCourtRequest) => apiRequest<Court>('PUT', `/courts/${encodeURIComponent(id)}`, { body: request }),
  remove: (id: string) => apiRequest<void>('DELETE', `/courts/${encodeURIComponent(id)}`),
  getSettings: () => apiRequest<HallSettings>('GET', '/hall-settings'),
  updateSettings: (request: UpdateHallSettingsRequest) => apiRequest<HallSettings>('PUT', '/hall-settings', { body: request }),
  /** Israeli holidays from Hebcal (via our API, cached server-side). `from`/`to` are "YYYY-MM-DD". */
  holidays: (from: string, to: string) =>
    apiRequest<Holiday[]>('GET', `/holidays?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`),
}

import type { HealthResponse, MetaResponse } from '../models/apiStatus'
import { apiGet } from './apiClient'

export const statusService = {
  getHealth: (signal?: AbortSignal) => apiGet<HealthResponse>('/health', signal),
  getMeta: (signal?: AbortSignal) => apiGet<MetaResponse>('/meta', signal),
}

import type { HomeSummary } from '../models/home'
import { apiRequest } from './apiClient'

export const homeService = {
  summary: () => apiRequest<HomeSummary>('GET', '/me/home'),
}

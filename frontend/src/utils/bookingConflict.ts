import type { BookingAlternative } from '../models/booking'
import { ApiError } from '../services/apiClient'

/** Extracts the server's suggested alternatives from a 409 booking-conflict Problem Details, or null for any other error. */
export function getBookingAlternatives(error: unknown): BookingAlternative[] | null {
  if (!(error instanceof ApiError) || error.status !== 409 || !error.problem.type?.endsWith('/booking-conflict')) return null
  const alternatives = error.problem.alternatives
  return Array.isArray(alternatives) ? (alternatives as BookingAlternative[]) : []
}

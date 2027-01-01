import { ApiError } from '../services/apiClient'

export const isConflict = (error: unknown): error is ApiError => error instanceof ApiError && error.status === 409

/** Why the server refused with 409. A conflict has many causes, only the server knows which, and it answers in the page's language. */
export const conflictMessage = (error: unknown): string | null => (isConflict(error) ? (error.problem.title ?? null) : null)

/** Like `conflictMessage`, and also the reason of a 403. Only for bookings, payments and the player form: elsewhere the server's 403 is not in the page's language. */
export const refusalMessage = (error: unknown): string | null =>
  error instanceof ApiError && error.status === 403 ? (error.problem.title ?? null) : conflictMessage(error)

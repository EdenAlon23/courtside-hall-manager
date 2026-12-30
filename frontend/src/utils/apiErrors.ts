import { ApiError } from '../services/apiClient'

export const isConflict = (error: unknown): error is ApiError => error instanceof ApiError && error.status === 409

/** Why the server refused with 409. A conflict has many causes, only the server knows which, and it answers in the page's language. */
export const conflictMessage = (error: unknown): string | null => (isConflict(error) ? (error.problem.title ?? null) : null)

import type { DeleteAccountRequest } from '../models/auth'
import { apiRequest } from './apiClient'

/** The signed-in user's privacy rights: a copy of all their data, and deleting the account. */
export const privacyService = {
  /** Everything the server stores about the user, as returned by GET /me/data (kept as plain JSON for the download). */
  exportMyData: () => apiRequest<unknown>('GET', '/me/data'),
  deleteAccount: (request: DeleteAccountRequest) => apiRequest<void>('POST', '/me/delete', { body: request }),
}

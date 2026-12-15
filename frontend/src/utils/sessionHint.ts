/**
 * A non-secret "this browser probably has a session" flag. The refresh cookie is HttpOnly (JS cannot see it),
 * so without this hint every first-time visitor would fire a refresh request that can only answer 401.
 * The flag holds no token or user data; if it is wrong in either direction the app still behaves correctly
 * (a stale flag costs one 401, a missing flag means the user logs in again).
 */
const KEY = 'cs_session_hint'

export function hasSessionHint(): boolean {
  try {
    return window.localStorage.getItem(KEY) === '1'
  } catch {
    return true // storage blocked: fall back to always trying the refresh
  }
}

export function setSessionHint(present: boolean): void {
  try {
    if (present) window.localStorage.setItem(KEY, '1')
    else window.localStorage.removeItem(KEY)
  } catch {
    // storage unavailable (private mode, blocked site data): nothing to remember
  }
}

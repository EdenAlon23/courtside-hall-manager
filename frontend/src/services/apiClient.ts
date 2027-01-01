/**
 * The single place that talks HTTP. Pages and components never call fetch directly:
 * they go through a feature service (authService, courtService, ...) that uses this client.
 *
 * Auth model: the short-lived access token is kept in memory only (not localStorage, so an XSS bug
 * cannot read it from storage). On a 401 the client asks the auth layer to refresh once via the
 * HttpOnly refresh cookie, then retries the request.
 */

import { trackRequest } from './requestActivity'
import { getLang } from '../i18n'
import { localizeData } from '../i18n/dataText'
const API_BASE = import.meta.env.VITE_API_BASE ?? '/api/v1'

export class ApiError extends Error {
  readonly status: number
  readonly traceId: string | undefined
  readonly fieldErrors: Record<string, string[]>
  /** The full Problem Details body, for feature-specific extensions (e.g. booking conflicts and alternatives). */
  readonly problem: ProblemDetails

  constructor(status: number, message: string, traceId?: string, fieldErrors: Record<string, string[]> = {}, problem: ProblemDetails = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.traceId = traceId
    this.fieldErrors = fieldErrors
    this.problem = problem
  }
}

/**
 * The site and the API are deployed separately, so a new screen can be live before its endpoint is. An unknown route answers with
 * the framework's plain "Not Found" (or 405 when only the method is new), while a missing record names what was not found.
 */
export function isEndpointMissing(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 405 || (error.status === 404 && error.message === 'Not Found'))
}

/**
 * Retry rule for loading data. The server's "no" (400, 403, 404, ...) is the same on every try, and retrying it only keeps
 * the visitor on a loading screen for 7 seconds. Network errors, 5xx (a server that is waking up), 408 and 429 may pass.
 */
export function shouldRetryQuery(failures: number, error: unknown): boolean {
  const isFinal = error instanceof ApiError && error.status >= 400 && error.status < 500 && error.status !== 408 && error.status !== 429
  return !isFinal && failures < 3
}

export interface ProblemDetails {
  type?: string
  title?: string
  detail?: string
  traceId?: string
  errors?: Record<string, string[]>
  [extension: string]: unknown
}

type HttpMethod = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'

interface RequestOptions {
  /** JSON-serialized, except FormData, which is sent as multipart (the browser sets the boundary). */
  body?: unknown
  /** Read the response as a Blob (images) instead of JSON. */
  asBlob?: boolean
  signal?: AbortSignal | undefined
  /** Internal: skip the refresh-and-retry step (used by the refresh call itself). */
  skipAuthRetry?: boolean
}

let accessToken: string | null = null
let refreshHandler: (() => Promise<string | null>) | null = null

export function setAccessToken(token: string | null): void {
  accessToken = token
}

/** Registered by AuthContext so the client can renew the session without importing React state. */
export function setRefreshHandler(handler: (() => Promise<string | null>) | null): void {
  refreshHandler = handler
}

export async function apiRequest<T>(method: HttpMethod, path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(method, path, options)

  if (response.status === 401 && !options.skipAuthRetry && refreshHandler && accessToken) {
    const renewed = await refreshHandler()
    if (renewed) {
      return parse<T>(await send(method, path, options), options.asBlob)
    }
  }
  return parse<T>(response, options.asBlob)
}

export const apiGet = <T>(path: string, signal?: AbortSignal) => apiRequest<T>('GET', path, { signal })

function send(method: HttpMethod, path: string, { body, signal }: RequestOptions): Promise<Response> {
  const isForm = body instanceof FormData
  // Accept-Language makes the API answer validation messages in the UI's language.
  const headers: Record<string, string> = { Accept: 'application/json', 'Accept-Language': getLang() }
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`

  const init: RequestInit = { method, headers, credentials: 'same-origin' }
  if (body !== undefined) init.body = isForm ? body : JSON.stringify(body)
  if (signal) init.signal = signal
  return trackRequest(() => fetch(`${API_BASE}${path}`, init))
}

async function parse<T>(response: Response, asBlob = false): Promise<T> {
  if (!response.ok) {
    // Localized like any other answer: a conflict carries the names of free courts.
    const problem = localizeData((await response.json().catch(() => ({}))) as ProblemDetails)
    throw new ApiError(
      response.status,
      problem.title ?? problem.detail ?? response.statusText,
      problem.traceId,
      problem.errors ?? {},
      problem,
    )
  }
  if (response.status === 204) return undefined as T
  if (asBlob) return (await response.blob()) as T
  // Demo data is stored in Hebrew; in English mode the known values are swapped for English (i18n/dataText.ts).
  return localizeData((await response.json()) as T)
}

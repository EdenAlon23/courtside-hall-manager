/**
 * The single place that talks HTTP. Pages and components never call fetch directly:
 * they go through a feature service (e.g. statusService) that uses this client.
 */
const API_BASE = import.meta.env.VITE_API_BASE ?? '/api/v1'

export class ApiError extends Error {
  readonly status: number
  readonly traceId: string | undefined

  constructor(status: number, message: string, traceId?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.traceId = traceId
  }
}

interface ProblemDetails {
  title?: string
  detail?: string
  traceId?: string
}

export async function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  const init: RequestInit = {
    method: 'GET',
    headers: { Accept: 'application/json' },
    credentials: 'same-origin',
  }
  if (signal) init.signal = signal

  const response = await fetch(`${API_BASE}${path}`, init)

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails
    throw new ApiError(response.status, problem.title ?? problem.detail ?? response.statusText, problem.traceId)
  }
  return (await response.json()) as T
}

/** Mirrors Courtside.Api.Controllers.MetaResponse (backend DTO). */
export interface MetaResponse {
  name: string
  version: string
  environment: string
  serverTimeUtc: string
  hallLocalTime: string
}

/** Mirrors the JSON written by the API health endpoint. */
export interface HealthResponse {
  status: 'Healthy' | 'Degraded' | 'Unhealthy'
  checks: Record<string, string>
}

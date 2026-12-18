import type { NbaScoreboard, RecordGameRequest, TeamGame, TwinsResponse } from '../models/stats'
import { apiRequest } from './apiClient'

const games = (teamId: string) => `/teams/${encodeURIComponent(teamId)}/games`

export const statsService = {
  games: (teamId: string) => apiRequest<TeamGame[]>('GET', games(teamId)),
  recordGame: (teamId: string, request: RecordGameRequest) => apiRequest<TeamGame>('POST', games(teamId), { body: request }),
  deleteGame: (teamId: string, gameId: string) => apiRequest<void>('DELETE', `${games(teamId)}/${encodeURIComponent(gameId)}`),
  twins: () => apiRequest<TwinsResponse>('GET', '/stats/twins'),
  scoreboard: () => apiRequest<NbaScoreboard>('GET', '/nba/scoreboard'),
}

/** Same-origin image URLs (the API proxies ESPN), so the site's CSP and COEP need no third-party host. */
const API_BASE = import.meta.env.VITE_API_BASE ?? '/api/v1'
export const nbaPlayerImage = (nbaId: number) => `${API_BASE}/nba/images/players/${nbaId}`
export const nbaTeamLogo = (abbreviation: string) => `${API_BASE}/nba/images/teams/${encodeURIComponent(abbreviation)}`

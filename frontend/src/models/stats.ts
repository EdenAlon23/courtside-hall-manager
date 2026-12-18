/** Mirrors Courtside.Core.Dtos.StatsDtos. */

export interface StatLine {
  playerId: string
  minutes: number
  points: number
  rebounds: number
  assists: number
  steals: number
  blocks: number
  turnovers: number
  fieldGoalsMade: number
  fieldGoalsAttempted: number
  threePointersMade: number
  threePointersAttempted: number
  freeThrowsMade: number
  freeThrowsAttempted: number
}

export interface RecordGameRequest {
  playedOn: string
  opponent: string | null
  teamScore: number | null
  opponentScore: number | null
  lines: StatLine[]
}

export interface GameLine {
  playerId: string
  playerName: string
  jerseyNumber: number | null
  stats: StatLine
}

export interface TeamGame {
  id: string
  teamId: string
  playedOn: string
  opponent: string | null
  teamScore: number
  opponentScore: number | null
  lines: GameLine[]
}

/** Per-game averages. Percentages are 0-100, null when there were no attempts. */
export interface StatAverages {
  games: number
  minutes: number
  points: number
  rebounds: number
  assists: number
  steals: number
  blocks: number
  turnovers: number
  fieldGoalPct: number | null
  threePointPct: number | null
  freeThrowPct: number | null
}

export interface NbaPlayerMatch {
  nbaId: number
  name: string
  teamAbbreviation: string
  teamName: string
  position: string | null
  similarity: number
  stats: StatAverages
}

export interface NbaTeamMatch {
  abbreviation: string
  name: string
  color: string | null
  record: string | null
  similarity: number
  stats: StatAverages
}

export interface TeamRef {
  id: string
  name: string
  color: string
}

export interface PlayerTwin {
  playerId: string
  fullName: string
  jerseyNumber: number | null
  teams: TeamRef[]
  averages: StatAverages
  matches: NbaPlayerMatch[]
}

export interface TeamTwin {
  teamId: string
  name: string
  color: string
  imageUpdatedAt: string | null
  averages: StatAverages
  matches: NbaTeamMatch[]
}

export interface TwinsResponse {
  players: PlayerTwin[]
  teams: TeamTwin[]
  nbaAvailable: boolean
  nbaSeason: string | null
  nbaUpdatedAt: string | null
}

export interface NbaScoreTeam {
  abbreviation: string
  name: string
  color: string | null
  score: number | null
  winner: boolean
}

export type NbaGameState = 'pre' | 'in' | 'post'

export interface NbaGame {
  id: string
  startUtc: string
  state: NbaGameState
  detail: string
  home: NbaScoreTeam
  away: NbaScoreTeam
}

export interface NbaScoreboard {
  games: NbaGame[]
  available: boolean
  fetchedAt: string
}

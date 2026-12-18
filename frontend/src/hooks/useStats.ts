import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { RecordGameRequest } from '../models/stats'
import { statsService } from '../services/statsService'

/** ['stats', ...] holds game logs and the twins table; recording or deleting a game refreshes both. */
const STATS = ['stats'] as const

export const useTeamGames = (teamId: string) =>
  useQuery({ queryKey: [...STATS, 'games', teamId], queryFn: () => statsService.games(teamId), enabled: Boolean(teamId) })

export const useTwins = () => useQuery({ queryKey: [...STATS, 'twins'], queryFn: statsService.twins, staleTime: 5 * 60_000 })

/** Live scores: refreshed every 30 s while a game is on, every 5 min otherwise, and never while the tab is hidden. */
export const useScoreboard = () =>
  useQuery({
    queryKey: ['nba', 'scoreboard'],
    queryFn: statsService.scoreboard,
    refetchInterval: (query) => (query.state.data?.games.some((g) => g.state === 'in') ? 30_000 : 5 * 60_000),
    refetchIntervalInBackground: false,
  })

export function useRecordGame(teamId: string) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: (request: RecordGameRequest) => statsService.recordGame(teamId, request),
    onSuccess: () => client.invalidateQueries({ queryKey: STATS }),
  })
}

export function useDeleteGame(teamId: string) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: (gameId: string) => statsService.deleteGame(teamId, gameId),
    onSuccess: () => client.invalidateQueries({ queryKey: STATS }),
  })
}

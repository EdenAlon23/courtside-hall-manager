import { useQuery } from '@tanstack/react-query'
import { homeService } from '../services/homeService'
import { HOME_ROOT } from './queryKeys'

const POLL_MS = 60_000

/**
 * The signed-in user's home summary. The user id is part of the key, so switching accounts never shows the previous person's numbers.
 * `poll` keeps the unread badge fresh; it stops after an error (for example while the server has no such endpoint yet).
 */
export function useHomeSummary(userId: string | undefined, { enabled = true, poll = false } = {}) {
  return useQuery({
    queryKey: [...HOME_ROOT, userId],
    queryFn: homeService.summary,
    enabled: enabled && userId !== undefined,
    staleTime: 5_000,
    refetchInterval: (query) => (poll && query.state.status !== 'error' ? POLL_MS : false),
  })
}

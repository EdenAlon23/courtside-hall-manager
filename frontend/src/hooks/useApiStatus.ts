import { useQuery } from '@tanstack/react-query'
import { statusService } from '../services/statusService'

/**
 * The free Render instance sleeps when idle and can take ~1 minute to wake.
 * We keep retrying quietly so the UI can show a friendly "waking up" state instead of an error.
 */
export function useApiStatus() {
  return useQuery({
    queryKey: ['api', 'meta'],
    queryFn: ({ signal }) => statusService.getMeta(signal),
    retry: 6,
    retryDelay: (attempt) => Math.min(2000 * 2 ** attempt, 15000),
    staleTime: 60_000,
  })
}

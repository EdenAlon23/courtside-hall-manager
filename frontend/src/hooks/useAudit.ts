import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { auditService } from '../services/auditService'

export function useAuditLog(action: string, page: number, enabled: boolean) {
  return useQuery({
    queryKey: ['audit', { action, page }],
    queryFn: () => auditService.search(action, page),
    placeholderData: keepPreviousData,
    enabled,
    // Always fresh: this is the security record.
    staleTime: 0,
  })
}

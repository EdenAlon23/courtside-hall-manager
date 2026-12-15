import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { AiQuota, DraftMessageRequest } from '../models/ai'
import { aiService } from '../services/aiService'

const QUOTA = ['ai', 'quota'] as const

export const useAiQuota = (enabled: boolean) => useQuery({ queryKey: QUOTA, queryFn: aiService.quota, enabled, staleTime: 60_000 })

/** Every answer carries the updated quota, so the counter refreshes without another request. */
function useQuotaAwareMutation<TVariables, TResult extends { quota: AiQuota }>(fn: (variables: TVariables) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: (result) => queryClient.setQueryData(QUOTA, result.quota),
    onError: () => void queryClient.invalidateQueries({ queryKey: QUOTA }),
  })
}

export const useParseBooking = () => useQuotaAwareMutation((text: string) => aiService.parseBooking(text))

export const useDraftMessage = () => useQuotaAwareMutation((request: DraftMessageRequest) => aiService.draftMessage(request))

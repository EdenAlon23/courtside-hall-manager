import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { UpsertCourtRequest } from '../models/court'
import { courtService } from '../services/courtService'

const COURTS_KEY = ['courts'] as const

export function useCourts(includeInactive: boolean) {
  return useQuery({
    queryKey: [...COURTS_KEY, { includeInactive }],
    queryFn: () => courtService.list(includeInactive),
  })
}

export function useSaveCourt() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, request }: { id?: string | undefined; request: UpsertCourtRequest }) =>
      id ? courtService.update(id, request) : courtService.create(request),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: COURTS_KEY }),
  })
}

export function useDeleteCourt() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => courtService.remove(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: COURTS_KEY }),
  })
}

export function useHallSettings() {
  return useQuery({ queryKey: ['hall-settings'], queryFn: courtService.getSettings, staleTime: 5 * 60_000 })
}

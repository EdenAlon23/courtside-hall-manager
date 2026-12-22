import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { UpdateHallSettingsRequest, UpsertCourtRequest } from '../models/court'
import { courtService } from '../services/courtService'
import { BOOKINGS_ROOT } from './useBookings'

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
    onSuccess: () =>
      Promise.all([queryClient.invalidateQueries({ queryKey: COURTS_KEY }), queryClient.invalidateQueries({ queryKey: BOOKINGS_ROOT })]),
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

export function useUpdateHallSettings() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: UpdateHallSettingsRequest) => courtService.updateSettings(request),
    onSuccess: (settings) => {
      queryClient.setQueryData(['hall-settings'], settings)
      // The availability grid is built from the opening hours, slot length and peak hours.
      return queryClient.invalidateQueries({ queryKey: BOOKINGS_ROOT })
    },
  })
}

/** Holidays rarely change: keep them for a day, and never let a Hebcal hiccup show an error. */
export function useHolidays(from: string, to: string) {
  return useQuery({
    queryKey: ['holidays', from, to],
    queryFn: () => courtService.holidays(from, to),
    staleTime: 24 * 60 * 60_000,
    retry: false,
  })
}

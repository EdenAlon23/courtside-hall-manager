import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { CreateBookingRequest, CreateSeriesRequest, IsoDate, RecordPaymentRequest } from '../models/booking'
import { bookingService } from '../services/bookingService'

// One prefix for everything that changes when a booking changes, so a single invalidation refreshes calendar, lists and reports.
export const BOOKINGS_ROOT = ['bookings'] as const

export function useAvailability(date: IsoDate) {
  return useQuery({ queryKey: [...BOOKINGS_ROOT, 'availability', date], queryFn: () => bookingService.availability(date) })
}

/** The week view (story B2/D1): one court, the 7 days starting `start`. `courtId` is required by the endpoint. */
export function useWeekAvailability(start: IsoDate, courtId: string | null) {
  return useQuery({
    queryKey: [...BOOKINGS_ROOT, 'availability-week', start, courtId],
    queryFn: () => bookingService.weekAvailability(start, courtId as string),
    enabled: courtId !== null,
  })
}

export function useBookingsInRange(fromUtc: string, toUtc: string, enabled = true) {
  return useQuery({
    queryKey: [...BOOKINGS_ROOT, 'list', fromUtc, toUtc],
    queryFn: () => bookingService.list(fromUtc, toUtc),
    enabled,
  })
}

export function useTeams(enabled = true) {
  return useQuery({ queryKey: ['teams'], queryFn: bookingService.teams, enabled, staleTime: 5 * 60_000 })
}

export function useOutstandingReport() {
  return useQuery({ queryKey: [...BOOKINGS_ROOT, 'outstanding'], queryFn: bookingService.outstanding })
}

function useInvalidatingMutation<TVariables, TResult>(mutationFn: (variables: TVariables) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: BOOKINGS_ROOT }),
  })
}

export const useCreateBooking = () => useInvalidatingMutation((request: CreateBookingRequest) => bookingService.create(request))

/** A dry run only previews the series (nothing is written), so it must not invalidate/refetch any cached data. */
export function useCreateSeries() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ request, dryRun }: { request: CreateSeriesRequest; dryRun: boolean }) => bookingService.createSeries(request, dryRun),
    onSuccess: (_result, { dryRun }) => {
      if (dryRun) return undefined
      return queryClient.invalidateQueries({ queryKey: BOOKINGS_ROOT })
    },
  })
}

export const useCancelBooking = () =>
  useInvalidatingMutation(({ id, reason }: { id: string; reason: string | null }) => bookingService.cancel(id, reason))

export const useApproveBooking = () => useInvalidatingMutation((id: string) => bookingService.approve(id))

export const useRejectBooking = () =>
  useInvalidatingMutation(({ id, reason }: { id: string; reason: string | null }) => bookingService.reject(id, reason))

export const useRecordPayment = () =>
  useInvalidatingMutation(({ id, request }: { id: string; request: RecordPaymentRequest }) => bookingService.recordPayment(id, request))

import { keepPreviousData, queryOptions, useMutation, useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query'
import type { Booking, CreateBookingRequest, CreateSeriesRequest, IsoDate, MoveBookingRequest, RecordPaymentRequest } from '../models/booking'
import { bookingService } from '../services/bookingService'
import { isConflict } from '../utils/apiErrors'
import { addDays, utcRangeAround } from '../utils/hallTime'
import { BOOKINGS_ROOT, EVENTS_ROOT, HOME_ROOT, RSVP_REPORT_ROOT } from './queryKeys'

/** A booking can carry a team practice, so a change also refreshes the events, their answers and the home page. */
const refreshAfterBookingChange = (client: QueryClient) =>
  Promise.all([BOOKINGS_ROOT, EVENTS_ROOT, HOME_ROOT, RSVP_REPORT_ROOT].map((queryKey) => client.invalidateQueries({ queryKey })))

export const availabilityQuery = (date: IsoDate) =>
  queryOptions({ queryKey: [...BOOKINGS_ROOT, 'availability', date], queryFn: () => bookingService.availability(date) })

export function useAvailability(date: IsoDate, enabled = true) {
  return useQuery({ ...availabilityQuery(date), enabled })
}

/** The price and the status of a booking before it is made. One try only: the form works without it. */
export function useBookingPreview(request: CreateBookingRequest | null) {
  return useQuery({
    queryKey: [...BOOKINGS_ROOT, 'preview', request],
    queryFn: () => bookingService.preview(request as CreateBookingRequest),
    enabled: request !== null,
    placeholderData: keepPreviousData,
    staleTime: 30_000,
    retry: false,
  })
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

/** The server answers for at most 62 days at a time, and `utcRangeAround` adds a day on each side. */
const MAX_DAYS_PER_REQUEST = 60

/** The caller's bookings over `days` days from `from`; a long range is asked for in parts. */
export function useBookingsInDays(from: IsoDate, days: number, enabled = true) {
  return useQuery({
    queryKey: [...BOOKINGS_ROOT, 'days', from, days],
    queryFn: async () => {
      const parts = Array.from({ length: Math.ceil(days / MAX_DAYS_PER_REQUEST) }, (_, i) => {
        const start = i * MAX_DAYS_PER_REQUEST
        return utcRangeAround(addDays(from, start), Math.min(MAX_DAYS_PER_REQUEST, days - start))
      })
      const lists = await Promise.all(parts.map(({ fromUtc, toUtc }) => bookingService.list(fromUtc, toUtc)))
      // The parts overlap by their extra days.
      return [...new Map(lists.flat().map((booking) => [booking.id, booking])).values()]
    },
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
    onSuccess: () => refreshAfterBookingChange(queryClient),
    // A conflict means the screen is out of date: load it again, without holding back the message.
    onError: (error) => {
      if (isConflict(error)) void refreshAfterBookingChange(queryClient)
    },
  })
}

/** Does not wait for the refresh: the form closes at once, before its own hours come back as taken. */
export function useCreateBooking() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateBookingRequest) => bookingService.create(request),
    onSuccess: () => void refreshAfterBookingChange(queryClient),
    onError: (error) => {
      if (isConflict(error)) void refreshAfterBookingChange(queryClient)
    },
  })
}

export const useMoveBooking = () =>
  useInvalidatingMutation(({ id, request }: { id: string; request: MoveBookingRequest }) => bookingService.move(id, request))

/** A dry run only previews the series (nothing is written), so it must not invalidate/refetch any cached data. */
export function useCreateSeries() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ request, dryRun }: { request: CreateSeriesRequest; dryRun: boolean }) => bookingService.createSeries(request, dryRun),
    onSuccess: (_result, { dryRun }) => {
      if (dryRun) return undefined
      return refreshAfterBookingChange(queryClient)
    },
  })
}

export const useCancelBooking = () =>
  useInvalidatingMutation(({ id, reason }: { id: string; reason: string | null }) => bookingService.cancel(id, reason))

export const useApproveBooking = () => 
  useInvalidatingMutation(({ id, version }: Pick<Booking, 'id' | 'version'>) => bookingService.approve(id, version))

export const useRejectBooking = () =>
  useInvalidatingMutation(({ id, reason }: { id: string; reason: string | null }) => bookingService.reject(id, reason))

export const useRecordPayment = () =>
  useInvalidatingMutation(({ id, request }: { id: string; request: RecordPaymentRequest }) => bookingService.recordPayment(id, request))

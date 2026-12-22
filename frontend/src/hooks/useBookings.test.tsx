import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import type { CreateSeriesRequest, SeriesResult } from '../models/booking'
import { bookingService } from '../services/bookingService'
import { useCreateSeries } from './useBookings'

vi.mock('../services/bookingService', () => ({
  bookingService: { createSeries: vi.fn() },
}))

const createSeries = vi.mocked(bookingService.createSeries)

const request: CreateSeriesRequest = {
  courtId: 'c1',
  teamId: 't1',
  dayOfWeek: 'Sunday',
  startTime: '18:00',
  durationMinutes: 60,
  fromDate: '2027-01-03',
  toDate: '2027-02-03',
  notes: null,
}

function result(dryRun: boolean): SeriesResult {
  return { seriesId: dryRun ? null : 's1', dryRun, pricePerOccurrence: 100, occurrences: [], created: [] }
}

describe('useCreateSeries', () => {
  afterEach(() => vi.clearAllMocks())

  it('does not invalidate any cached query after a dry run (nothing was written)', async () => {
    createSeries.mockResolvedValue(result(true))
    const client = new QueryClient()
    const invalidateSpy = vi.spyOn(client, 'invalidateQueries')
    const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>

    const { result: hookResult } = renderHook(() => useCreateSeries(), { wrapper })
    hookResult.current.mutate({ request, dryRun: true })

    await waitFor(() => expect(hookResult.current.isSuccess).toBe(true))
    expect(invalidateSpy).not.toHaveBeenCalled()
  })

  it('invalidates the bookings cache after a real (non-dry-run) save', async () => {
    createSeries.mockResolvedValue(result(false))
    const client = new QueryClient()
    const invalidateSpy = vi.spyOn(client, 'invalidateQueries')
    const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>

    const { result: hookResult } = renderHook(() => useCreateSeries(), { wrapper })
    hookResult.current.mutate({ request, dryRun: false })

    await waitFor(() => expect(hookResult.current.isSuccess).toBe(true))
    expect(invalidateSpy).toHaveBeenCalledWith({ queryKey: ['bookings'] })
  })
})

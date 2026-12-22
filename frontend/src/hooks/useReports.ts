import { useQuery } from '@tanstack/react-query'
import type { IsoDate } from '../models/booking'
import { reportService } from '../services/reportService'

export function useUtilizationReport(from: IsoDate, to: IsoDate, courtId: string | null) {
  return useQuery({
    queryKey: ['reports', 'utilization', from, to, courtId],
    queryFn: () => reportService.utilization(from, to, courtId),
  })
}

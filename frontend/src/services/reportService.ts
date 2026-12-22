import type { IsoDate } from '../models/booking'
import type { UtilizationReport } from '../models/report'
import { apiRequest } from './apiClient'

export const reportService = {
  /** GET /reports/utilization. `courtId` null means every active court. */
  utilization: (from: IsoDate, to: IsoDate, courtId: string | null) =>
    apiRequest<UtilizationReport>(
      'GET',
      `/reports/utilization?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}${
        courtId ? `&courtId=${encodeURIComponent(courtId)}` : ''
      }`,
    ),
}

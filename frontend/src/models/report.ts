import type { DayOfWeek, IsoDate } from './booking'

/** Hours rounded to 2 digits; utilization is bookedHours/availableHours from 0 to 1, rounded to 4 digits. */
export interface UtilizationSummary {
  bookedHours: number
  availableHours: number
  utilization: number
}

/** One active court's utilization within the report range. `courts` always lists every active court. */
export interface CourtUtilization extends UtilizationSummary {
  courtId: string
  courtName: string
}

/** One weekday/hour cell of the heatmap. `hour` 18 means 18:00-19:00, in the hall time zone. */
export interface UtilizationCell extends UtilizationSummary {
  dayOfWeek: DayOfWeek
  hour: number
}

/** Mirrors the response of GET /api/v1/reports/utilization (docs/api-contracts/utilization-report.md). */
export interface UtilizationReport {
  from: IsoDate
  to: IsoDate
  total: UtilizationSummary
  courts: CourtUtilization[]
  cells: UtilizationCell[]
}

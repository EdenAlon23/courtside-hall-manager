/** Mirrors Courtside.Core.Dtos.CourtDto. */
export interface Court {
  id: string
  name: string
  description: string | null
  hourlyRate: number
  peakHourlyRate: number | null
  isActive: boolean
  sortOrder: number
  /** False for a court that is already small: it is booked whole. */
  allowsHalfBooking: boolean
}

/** Mirrors Courtside.Core.Dtos.UpsertCourtRequest. */
export interface UpsertCourtRequest {
  name: string
  description?: string | null | undefined
  hourlyRate: number
  peakHourlyRate?: number | null | undefined
  isActive: boolean
  sortOrder: number
  allowsHalfBooking: boolean
}

/** Mirrors Courtside.Core.Dtos.HallSettingsDto. Times are "HH:mm:ss". */
export interface HallSettings {
  name: string
  timeZoneId: string
  openTime: string
  closeTime: string
  slotMinutes: number
  minBookingMinutes: number
  cancellationHours: number
  requiresApproval: boolean
  peakStart: string | null
  peakEnd: string | null
}

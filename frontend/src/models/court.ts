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
  /** Street address for the Maps/Waze links; null until the admin sets it. */
  address?: string | null
}

/** Mirrors Courtside.Core.Dtos.UpdateHallSettingsRequest. Times are "HH:mm:ss". */
export type UpdateHallSettingsRequest = Omit<HallSettings, 'timeZoneId'>

/** Mirrors Courtside.Core.Dtos.HolidayDto (data from Hebcal). */
export interface Holiday {
  /** "YYYY-MM-DD" */
  date: string
  title: string
  /** Hebcal subcategory: "major", "minor", "modern", "fast", ... */
  category: string
  /** A day of rest: most halls are closed or run short hours. */
  isYomTov: boolean
}

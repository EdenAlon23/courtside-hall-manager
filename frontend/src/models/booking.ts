/** Mirrors Courtside.Core.Enums.BookingStatus (serialized as a string). */
export type BookingStatus = 'Pending' | 'Confirmed' | 'Cancelled' | 'Completed'

/**
 * Mirrors Courtside.Core.Enums.CourtArea: the whole court or one half.
 * Two halves can be booked at the same time; a full court blocks both.
 */
export type CourtArea = 'Full' | 'HalfA' | 'HalfB'

/** Mirrors Courtside.Core.Enums.PaymentMethod. */
export type PaymentMethod = 'Cash' | 'Transfer' | 'Bit' | 'Card'

/**
 * Hall-local wall-clock time without an offset, e.g. "2026-12-08T20:00:00".
 * The server owns time-zone conversion (BR-09); the UI only displays these strings.
 */
export type LocalDateTime = string

/** "YYYY-MM-DD" in the hall's calendar. */
export type IsoDate = string

/** Mirrors Courtside.Core.Dtos.BookingDto. */
export interface Booking {
  id: string
  courtId: string
  courtName: string
  area: CourtArea
  teamId: string | null
  teamName: string | null
  teamColor: string | null
  bookedByUserId: string
  bookedByName: string
  seriesId: string | null
  startUtc: string
  endUtc: string
  startLocal: LocalDateTime
  endLocal: LocalDateTime
  status: BookingStatus
  price: number
  paidAmount: number
  isLateCancellation: boolean
  cancellationReason: string | null
  notes: string | null
  canEdit: boolean
  /** Changes whenever the booking changes; approving sends the one on the screen. Missing only while an older server is still live. */
  version?: number
  createdAt: string
}

export interface Payment {
  id: string
  bookingId: string
  amount: number
  method: PaymentMethod
  paidAt: string
  reference: string | null
}

export interface BookingDetails {
  booking: Booking
  payments: Payment[]
}

export interface CreateBookingRequest {
  courtId: string
  teamId: string | null
  startLocal: LocalDateTime
  durationMinutes: number
  notes: string | null
  /** Also create a "practice" team event players can RSVP to (cancelled together with the booking). */
  createTeamEvent?: boolean
  area?: CourtArea
}

/** Body of PATCH /bookings/{id}. `notes` replaces the stored notes, so the current ones are always sent. */
export interface MoveBookingRequest {
  courtId: string
  startLocal: LocalDateTime
  durationMinutes: number
  notes: string | null
  area: CourtArea
}

export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday'

export interface CreateSeriesRequest {
  courtId: string
  teamId: string | null
  dayOfWeek: DayOfWeek
  startTime: string
  durationMinutes: number
  fromDate: IsoDate
  toDate: IsoDate
  notes: string | null
  area?: CourtArea
}

export type SeriesOccurrenceState = 'Available' | 'Conflict' | 'Past'

export interface SeriesResult {
  seriesId: string | null
  dryRun: boolean
  pricePerOccurrence: number
  occurrences: { date: IsoDate; startLocal: LocalDateTime; endLocal: LocalDateTime; state: SeriesOccurrenceState }[]
  created: Booking[]
}

export interface AvailabilitySlot {
  startLocal: LocalDateTime
  endLocal: LocalDateTime
  /** The whole court is free. */
  isAvailable: boolean
  halfAAvailable: boolean
  halfBAvailable: boolean
  /** A booking covers this half, whether the slot is past or future (the *Available flags are false for any past slot). */
  halfABooked?: boolean
  halfBBooked?: boolean
}

export interface CourtAvailability {
  courtId: string
  courtName: string
  allowsHalfBooking: boolean
  slots: AvailabilitySlot[]
}

export interface Availability {
  date: IsoDate
  slotMinutes: number
  minBookingMinutes: number
  courts: CourtAvailability[]
}

/** Mirrors Courtside.Core.Enums.HourStatus (the week view, one entry per clock hour). */
export type HourStatus = 'Free' | 'Taken' | 'Partial' | 'Unavailable'

export interface WeekDayHour {
  hour: number
  status: HourStatus
}

export interface WeekDay {
  date: IsoDate
  hours: WeekDayHour[]
}

/** Mirrors the response of GET /availability/week: one court, 7 days, no booking details. */
export interface WeekAvailability {
  start: IsoDate
  courtId: string
  courtName: string
  allowsHalfBooking: boolean
  days: WeekDay[]
}

/** A free alternative the server suggests when the requested slot is taken. */
export interface BookingAlternative {
  courtId: string
  courtName: string
  startLocal: LocalDateTime
  endLocal: LocalDateTime
  area: CourtArea
}

export interface RecordPaymentRequest {
  amount: number
  method: PaymentMethod
  reference: string | null
}

export interface OutstandingRow {
  bookingId: string
  courtName: string
  teamName: string | null
  bookedByName: string
  startLocal: LocalDateTime
  status: BookingStatus
  isLateCancellation: boolean
  price: number
  paid: number
  outstanding: number
}

export interface OutstandingReport {
  rows: OutstandingRow[]
  totalOutstanding: number
}

/** Mirrors Courtside.Core.Dtos.TeamSummaryDto. */
export interface TeamSummary {
  id: string
  name: string
  ageGroup: string | null
  color: string
  coachUserId: string
  coachName: string
  /** When the team image last changed (ISO); null when the team has no image. */
  imageUpdatedAt?: string | null
}

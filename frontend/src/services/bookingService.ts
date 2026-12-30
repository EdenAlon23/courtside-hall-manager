import type {
  Availability,
  Booking,
  BookingDetails,
  CreateBookingRequest,
  CreateSeriesRequest,
  IsoDate,
  MoveBookingRequest,
  OutstandingReport,
  Payment,
  RecordPaymentRequest,
  SeriesResult,
  TeamSummary,
  WeekAvailability,
} from '../models/booking'
import { apiRequest } from './apiClient'

const byId = (id: string) => `/bookings/${encodeURIComponent(id)}`

export const bookingService = {
  availability: (date: IsoDate) => apiRequest<Availability>('GET', `/availability?date=${encodeURIComponent(date)}`),
  weekAvailability: (start: IsoDate, courtId: string) =>
    apiRequest<WeekAvailability>('GET', `/availability/week?start=${encodeURIComponent(start)}&courtId=${encodeURIComponent(courtId)}`),
  list: (fromUtc: string, toUtc: string) =>
    apiRequest<Booking[]>('GET', `/bookings?from=${encodeURIComponent(fromUtc)}&to=${encodeURIComponent(toUtc)}`),
  get: (id: string) => apiRequest<BookingDetails>('GET', byId(id)),
  create: (request: CreateBookingRequest) => apiRequest<Booking>('POST', '/bookings', { body: request }),
  move: (id: string, request: MoveBookingRequest) => apiRequest<Booking>('PATCH', byId(id), { body: request }),
  createSeries: (request: CreateSeriesRequest, dryRun: boolean) =>
    apiRequest<SeriesResult>('POST', `/bookings/series?dryRun=${dryRun}`, { body: request }),
  cancel: (id: string, reason: string | null) => apiRequest<Booking>('POST', `${byId(id)}/cancel`, { body: { reason } }),
  approve: (id: string) => apiRequest<Booking>('POST', `${byId(id)}/approve`),
  reject: (id: string, reason: string | null) => apiRequest<Booking>('POST', `${byId(id)}/reject`, { body: { reason } }),
  recordPayment: (id: string, request: RecordPaymentRequest) => apiRequest<Payment>('POST', `${byId(id)}/payments`, { body: request }),
  outstanding: () => apiRequest<OutstandingReport>('GET', '/reports/outstanding-payments'),
  teams: () => apiRequest<TeamSummary[]>('GET', '/teams'),
}

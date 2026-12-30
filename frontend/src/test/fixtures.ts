import type { AuthContextValue, AuthStatus } from '../context/authContextValue'
import type { User, UserRole } from '../models/auth'
import type { Booking } from '../models/booking'
import type { Court, HallSettings } from '../models/court'
import type { HomeSummary } from '../models/home'
import type { TeamEvent } from '../models/team'

const HOUR = 3_600_000

export const userWith = (role: UserRole): User => ({
  id: `u-${role}`,
  fullName: 'דנה כהן',
  email: 'dana@example.com',
  phone: null,
  role,
  isActive: true,
})

export function makeBooking(overrides: Partial<Booking> = {}): Booking {
  return {
    id: 'b1',
    courtId: 'c1',
    courtName: 'מגרש 1',
    area: 'Full',
    teamId: 't1',
    teamName: 'הפועל נוער',
    teamColor: '#F97316',
    bookedByUserId: 'u-Coach',
    bookedByName: 'דנה כהן',
    seriesId: null,
    startUtc: '2099-01-06T18:00:00Z',
    endUtc: '2099-01-06T20:00:00Z',
    startLocal: '2099-01-06T20:00:00',
    endLocal: '2099-01-06T22:00:00',
    status: 'Confirmed',
    price: 440,
    paidAmount: 0,
    isLateCancellation: false,
    cancellationReason: null,
    notes: 'להביא כדורים',
    canEdit: true,
    version: 1,
    createdAt: '2026-12-01T10:00:00Z',
    ...overrides,
  }
}

/** Starts in two hours, so it is in every "next 7 days" window whatever the date the tests run on. */
export function makeEvent(overrides: Partial<TeamEvent> = {}): TeamEvent {
  return {
    id: 'e1',
    teamId: 't1',
    teamName: 'הפועל נוער',
    teamColor: '#F97316',
    bookingId: 'b1',
    type: 'Practice',
    title: 'אימון כוח',
    startUtc: new Date(Date.now() + 2 * HOUR).toISOString(),
    endUtc: new Date(Date.now() + 4 * HOUR).toISOString(),
    startLocal: '2027-01-05T20:00:00',
    endLocal: '2027-01-05T22:00:00',
    location: 'מגרש 1',
    isCancelled: false,
    goingCount: 1,
    notGoingCount: 0,
    maybeCount: 0,
    rosterCount: 5,
    myRsvp: null,
    ...overrides,
  }
}

export const makeHome = (overrides: Partial<HomeSummary> = {}): HomeSummary => ({
  date: '2027-01-05',
  unreadMessages: 0,
  nextEvent: null,
  eventsAwaitingMyAnswer: 0,
  todayBookings: [],
  coach: null,
  admin: null,
  ...overrides,
})

export const makeCourt = (overrides: Partial<Court> = {}): Court => ({
  id: 'c1',
  name: 'מגרש 1',
  description: null,
  hourlyRate: 180,
  peakHourlyRate: 220,
  isActive: true,
  sortOrder: 1,
  allowsHalfBooking: true,
  ...overrides,
})

export const hallSettings: HallSettings = {
  name: 'אולם',
  timeZoneId: 'Asia/Jerusalem',
  openTime: '18:00:00',
  closeTime: '23:00:00',
  slotMinutes: 60,
  minBookingMinutes: 60,
  cancellationHours: 24,
  requiresApproval: false,
  peakStart: null,
  peakEnd: null,
}

export const authValue = (user: User | null, status: AuthStatus = user ? 'authenticated' : 'anonymous'): AuthContextValue =>
  ({ user, status, logout: vi.fn().mockResolvedValue(undefined) }) as unknown as AuthContextValue

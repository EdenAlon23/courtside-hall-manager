import type { Availability, CourtArea, IsoDate } from '../models/booking'
import { MAX_BOOKING_MINUTES, firstFreeStart, fittingMinutes, freeCourtAt, type SlotSelection } from './slotSelection'

/** What the booking form opens with. An empty court or time means "the form's own default". */
export interface BookingDraft {
  courtId: string
  date: IsoDate
  startTime: string
  /** Undefined means "use the form's default". */
  durationMinutes?: number | undefined
  /** Set only by the AI proposal. */
  teamId?: string | null | undefined
  area?: CourtArea | undefined
}

export const draftFromSelection = ({ courtId, date, startTime, minutes, area }: SlotSelection): BookingDraft => ({
  courtId,
  date,
  startTime,
  durationMinutes: minutes,
  area,
})

/** The form on the first free time of the day, or null when nothing is left. */
export function firstFreeDraft(day: Availability, preferredCourtId: string | null): BookingDraft | null {
  const first = firstFreeStart(day.courts, day.minBookingMinutes, preferredCourtId)
  if (!first) return null
  return {
    courtId: first.court.courtId,
    date: day.date,
    startTime: first.time,
    durationMinutes: fittingMinutes(first.court, first.time, first.area, day.minBookingMinutes),
    area: first.area,
  }
}

/** `/calendar?book=…`: a booking carried in the address, so it survives signing in. */
export interface BookingLink {
  /** "HH:mm", or "new" for the first free time. */
  book: string
  minutes: number | null
  area: CourtArea | null
}

const LINK_PARAMS = ['book', 'minutes', 'area'] as const
const AREAS: readonly string[] = ['Full', 'HalfA', 'HalfB'] satisfies CourtArea[]

/** The button "book a court", from any page. */
export const NEW_BOOKING_PATH = '/calendar?book=new'

export const newBookingPath = (date: IsoDate, courtId: string | null): string =>
  `/calendar?${new URLSearchParams({ ...(courtId ? { court: courtId } : {}), date, book: 'new' })}`

/** The calendar with this booking in the address. What is missing is left out, and the calendar fills it in. */
export function draftPath({ courtId, date, startTime, durationMinutes, area }: BookingDraft): string {
  const params = new URLSearchParams({ court: courtId, date, book: startTime || 'new' })
  if (durationMinutes) params.set('minutes', String(durationMinutes))
  if (area) params.set('area', area)
  return `/calendar?${params}`
}

export const hasBookingParams = (params: URLSearchParams): boolean => LINK_PARAMS.some((name) => params.has(name))

export function withoutBookingParams(params: URLSearchParams): URLSearchParams {
  const rest = new URLSearchParams(params)
  for (const name of LINK_PARAMS) rest.delete(name)
  return rest
}

/** Reads the address. Without a usable `book` there is nothing to open; an unusable length or area is dropped by itself. */
export function readBookingLink(params: URLSearchParams): BookingLink | null {
  const book = params.get('book') ?? ''
  if (book !== 'new' && !/^([01]\d|2[0-3]):[0-5]\d$/.test(book)) return null
  const minutes = params.get('minutes') ?? ''
  const area = params.get('area') ?? ''
  return {
    book,
    minutes: /^\d{1,3}$/.test(minutes) && Number(minutes) > 0 && Number(minutes) <= MAX_BOOKING_MINUTES ? Number(minutes) : null,
    area: AREAS.includes(area) ? (area as CourtArea) : null,
  }
}

/** The form for a link with an hour. Null when that hour is not on the hall's grid. What is taken is still shown: the form explains it. */
export function draftFromLink(day: Availability, link: BookingLink, courtId: string | null): BookingDraft | null {
  const isOnGrid = day.courts.some((court) => court.slots.some((slot) => slot.startLocal.slice(11, 16) === link.book))
  if (!isOnGrid) return null
  const min = day.minBookingMinutes
  const known = day.courts.find((court) => court.courtId === courtId)
  const free = freeCourtAt(known ? [known] : day.courts, link.book, min, null)
  const court = known ?? free?.court ?? day.courts[0]
  if (!court) return null
  const area = (court.allowsHalfBooking ? link.area : null) ?? free?.area ?? 'Full'
  const isUsableLength = link.minutes !== null && link.minutes >= min && link.minutes % day.slotMinutes === 0
  return {
    courtId: court.courtId,
    date: day.date,
    startTime: link.book,
    durationMinutes: isUsableLength && link.minutes !== null ? link.minutes : fittingMinutes(court, link.book, area, min),
    area,
  }
}

import { intlLocale, t } from '../i18n'
import type { DayOfWeek, IsoDate, LocalDateTime } from '../models/booking'

const HALL_TIME_ZONE = 'Asia/Jerusalem'

/** Today's date in the hall's calendar (not the browser's), as "YYYY-MM-DD". */
export function todayInHall(now: Date = new Date()): IsoDate {
  // en-CA formats as YYYY-MM-DD, which is exactly the ISO date we need.
  return new Intl.DateTimeFormat('en-CA', { timeZone: HALL_TIME_ZONE }).format(now)
}

/** The hall's wall clock right now, in the server's format: "2026-12-08T20:00:00". */
export function nowInHall(now: Date = new Date()): LocalDateTime {
  const time = new Intl.DateTimeFormat('en-GB', {
    timeZone: HALL_TIME_ZONE,
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hourCycle: 'h23',
  }).format(now)
  return `${todayInHall(now)}T${time}`
}

/** True for a real calendar date as "YYYY-MM-DD" in the years the server accepts. Dates in the URL can be anything. */
export function isIsoDate(value: string | null): value is IsoDate {
  if (!value || !/^(20\d{2}|2100)-\d{2}-\d{2}$/.test(value)) return false
  const parsed = new Date(`${value}T00:00:00Z`)
  // 2027-02-31 parses as March 3 in some engines and as an invalid date in others; neither round-trips.
  return !Number.isNaN(parsed.getTime()) && parsed.toISOString().startsWith(value)
}

/** Calendar arithmetic on "YYYY-MM-DD" done in UTC, so the browser's own DST rules never shift the date. */
export function addDays(date: IsoDate, days: number): IsoDate {
  const [y, m, d] = date.split('-').map(Number) as [number, number, number]
  return new Date(Date.UTC(y, m - 1, d + days)).toISOString().slice(0, 10)
}

/** The Sunday on or before `date` (the week view and series always start the week on Sunday). */
export function startOfWeek(date: IsoDate): IsoDate {
  const [y, m, d] = date.split('-').map(Number) as [number, number, number]
  return addDays(date, -new Date(Date.UTC(y, m - 1, d)).getUTCDay())
}

/** The 7 days of the week starting at `start` (expected to already be a Sunday). */
export function weekDates(start: IsoDate): IsoDate[] {
  return Array.from({ length: 7 }, (_, i) => addDays(start, i))
}

const DAY_NAMES: DayOfWeek[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

export function dayOfWeek(date: IsoDate): DayOfWeek {
  const [y, m, d] = date.split('-').map(Number) as [number, number, number]
  return DAY_NAMES[new Date(Date.UTC(y, m - 1, d)).getUTCDay()] as DayOfWeek
}

export const DAY_LABELS: Record<DayOfWeek, string> = {
  Sunday: t('ראשון'),
  Monday: t('שני'),
  Tuesday: t('שלישי'),
  Wednesday: t('רביעי'),
  Thursday: t('חמישי'),
  Friday: t('שישי'),
  Saturday: t('שבת'),
}

/** "2026-12-08T20:00:00" -> "20:00". */
export const timeOf = (local: LocalDateTime): string => local.slice(11, 16)

/** "2026-12-08T20:00:00" -> "2026-12-08". */
export const dateOf = (local: LocalDateTime): IsoDate => local.slice(0, 10)

/** Builds the wall-clock string the API expects: "2026-12-08" + "20:00" -> "2026-12-08T20:00". */
export const toLocalDateTime = (date: IsoDate, time: string): LocalDateTime => `${date}T${time.slice(0, 5)}`

/** "2026-12-08" -> "יום שלישי, 8 בדצמבר". */
export function formatDayHeading(date: IsoDate): string {
  const [y, m, d] = date.split('-').map(Number) as [number, number, number]
  return new Intl.DateTimeFormat(intlLocale(), { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' }).format(
    new Date(Date.UTC(y, m - 1, d)),
  )
}

/** "2026-12-08" -> "ג׳" in Hebrew, "Tue" in English, for the day strip. */
export function formatWeekday(date: IsoDate): string {
  const locale = intlLocale()
  return new Intl.DateTimeFormat(locale, { weekday: locale.startsWith('he') ? 'narrow' : 'short', timeZone: 'UTC' }).format(
    new Date(`${date}T00:00:00Z`),
  )
}

/** The 14 days offered around `date`: from today when that includes it, otherwise from the start of its week. */
export function stripDates(date: IsoDate, today: IsoDate): IsoDate[] {
  const start = date >= today && date <= addDays(today, 13) ? today : startOfWeek(date)
  return Array.from({ length: 14 }, (_, i) => addDays(start, i))
}

/** "2027-01-03" -> "3.1" (day.month), for compact weekday column headers. */
export function formatShortDate(date: IsoDate): string {
  const [y, m, d] = date.split('-').map(Number) as [number, number, number]
  return new Intl.DateTimeFormat(intlLocale(), { day: 'numeric', month: 'numeric', timeZone: 'UTC' }).format(new Date(Date.UTC(y, m - 1, d)))
}

/** The 7-day range starting at `start`, as text for the week navigator header. */
export function formatWeekRange(start: IsoDate): string {
  const end = addDays(start, 6)
  const [ys, ms, ds] = start.split('-').map(Number) as [number, number, number]
  const [ye, me, de] = end.split('-').map(Number) as [number, number, number]
  const startDate = new Date(Date.UTC(ys, ms - 1, ds))
  const endDate = new Date(Date.UTC(ye, me - 1, de))
  const full = new Intl.DateTimeFormat(intlLocale(), { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })
  if (ys === ye && ms === me) {
    const dayOnly = new Intl.DateTimeFormat(intlLocale(), { day: 'numeric', timeZone: 'UTC' })
    return `${dayOnly.format(startDate)}–${full.format(endDate)}`
  }
  return `${full.format(startDate)} – ${full.format(endDate)}`
}

/** UTC instant at the start of a hall-local day, padded by a day each side; the server filters precisely. */
export function utcRangeAround(from: IsoDate, days: number): { fromUtc: string; toUtc: string } {
  return { fromUtc: `${addDays(from, -1)}T00:00:00Z`, toUtc: `${addDays(from, days + 1)}T00:00:00Z` }
}

/** Minutes between two "HH:mm" strings. */
export function minutesBetween(start: string, end: string): number {
  const toMinutes = (t: string) => Number(t.slice(0, 2)) * 60 + Number(t.slice(3, 5))
  return toMinutes(end) - toMinutes(start)
}

/** "18:00" + 90 -> "19:30"; midnight is "00:00". */
export function addMinutes(time: string, minutes: number): string {
  const total = (minutesBetween('00:00', time) + minutes) % (24 * 60)
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`
}

/** Start times on the slot grid that still leave room for the minimum booking before closing. */
export function buildStartTimes(openTime: string, closeTime: string, slotMinutes: number, minBookingMinutes: number): string[] {
  const toMinutes = (t: string) => Number(t.slice(0, 2)) * 60 + Number(t.slice(3, 5))
  const pad = (n: number) => String(n).padStart(2, '0')
  const times: string[] = []
  for (let m = toMinutes(openTime); m + minBookingMinutes <= toMinutes(closeTime); m += slotMinutes) {
    times.push(`${pad(Math.floor(m / 60))}:${pad(m % 60)}`)
  }
  return times
}

/** Duration choices from the minimum up to 4 hours, on the slot grid. */
export function buildDurations(slotMinutes: number, minBookingMinutes: number, maxMinutes = 240): number[] {
  const durations: number[] = []
  for (let d = minBookingMinutes; d <= maxMinutes; d += slotMinutes) durations.push(d)
  return durations
}

export function formatDuration(minutes: number): string {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return t("{count} דק'", { count: rest })
  if (rest === 0) return hours === 1 ? t('שעה') : hours === 2 ? t('שעתיים') : t('{count} שעות', { count: hours })
  return t("{time} שע'", { time: `${hours}:${String(rest).padStart(2, '0')}` })
}

/**
 * "19:00–20:30" wrapped in Unicode LTR isolates (LRI…PDI). Inside Hebrew text the bidi algorithm would otherwise
 * lay the two times out right-to-left and show "20:30–19:00".
 */
export const timeRange = (start: string, end: string): string => `⁦${start.slice(0, 5)}–${end.slice(0, 5)}⁩`

/** timeRange for two hall-local date-times. */
export const timeRangeOf = (startLocal: LocalDateTime, endLocal: LocalDateTime): string => timeRange(timeOf(startLocal), timeOf(endLocal))

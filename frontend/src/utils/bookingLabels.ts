import type { Booking, BookingStatus, CourtArea, PaymentMethod, SeriesOccurrenceState } from '../models/booking'
import { t } from '../i18n'
import { seedText } from '../i18n/dataText'
import { formatShekels } from './currency'
import { dateOf, formatDayHeading, timeRangeOf } from './hallTime'

export const STATUS_LABELS: Record<BookingStatus, string> = {
  Pending: t('ממתין לאישור'),
  Confirmed: t('מאושר'),
  Cancelled: t('מבוטל'),
  Completed: t('הסתיים'),
}

export const STATUS_STYLES: Record<BookingStatus, string> = {
  Pending: 'bg-amber-100 text-amber-900',
  Confirmed: 'bg-emerald-100 text-emerald-900',
  Cancelled: 'bg-slate-200 text-slate-700',
  Completed: 'bg-sky-100 text-sky-900',
}

export const PAYMENT_METHOD_LABELS: Record<PaymentMethod, string> = {
  Cash: t('מזומן'),
  Transfer: t('העברה בנקאית'),
  Bit: 'Bit',
  Card: t('כרטיס אשראי'),
}

export const OCCURRENCE_LABELS: Record<SeriesOccurrenceState, string> = {
  Available: t('פנוי'),
  Conflict: t('תפוס'),
  Past: t('עבר'),
}

export const COURT_AREA_LABELS: Record<CourtArea, string> = {
  Full: t('מגרש מלא'),
  HalfA: t("חצי א' (ימין)"),
  HalfB: t("חצי ב' (שמאל)"),
}

export const courtAreaLabel = (area: CourtArea): string => COURT_AREA_LABELS[area]

/** "מגרש 1" for a full court, "מגרש 1 · חצי א' (ימין)" for a half. */
export const courtWithArea = (courtName: string, area: CourtArea | undefined): string =>
  !area || area === 'Full' ? courtName : `${courtName} · ${COURT_AREA_LABELS[area]}`

/** "מגרש 1, יום שלישי, 8 בדצמבר, 20:00–22:00": which booking an action was about. */
export const describeBooking = (booking: Booking): string =>
  [courtWithArea(booking.courtName, booking.area), formatDayHeading(dateOf(booking.startLocal)), timeRangeOf(booking.startLocal, booking.endLocal)].join(', ')

/** Whose booking it is, in a few words. All that a player sees is their own bookings. */
export const bookingName = (booking: Booking, isPlayer = false): string =>
  booking.teamName ?? (isPlayer ? t('ההזמנה שלי') : (booking.notes ? seedText(booking.notes) : t('הזמנה פרטית')))

/** Confirms a new booking, with its date: the form may have been on another day than the page. */
export const describeCreated = (booking: Booking): string =>
  t('ההזמנה נקלטה{status}: {booking}, {price}.', {
    status: booking.status === 'Pending' ? ` (${STATUS_LABELS.Pending})` : '',
    booking: describeBooking(booking),
    price: formatShekels(booking.price),
  })

/** Confirms a move with everything that may have changed: date, time, court, price and whether it waits for approval again. */
export function describeMoved(booking: Booking): string {
  const details = { booking: describeBooking(booking), price: formatShekels(booking.price) }
  return booking.status === 'Pending'
    ? t('ההזמנה הועברה: {booking}, {price}. היא מחכה לאישור מנהל האולם.', details)
    : t('ההזמנה הועברה: {booking}, {price}.', details)
}

import type { BookingStatus, CourtArea, PaymentMethod, SeriesOccurrenceState } from '../models/booking'

export const STATUS_LABELS: Record<BookingStatus, string> = {
  Pending: 'ממתין לאישור',
  Confirmed: 'מאושר',
  Cancelled: 'מבוטל',
  Completed: 'הסתיים',
}

export const STATUS_STYLES: Record<BookingStatus, string> = {
  Pending: 'bg-amber-100 text-amber-900',
  Confirmed: 'bg-emerald-100 text-emerald-900',
  Cancelled: 'bg-slate-200 text-slate-700',
  Completed: 'bg-sky-100 text-sky-900',
}

export const PAYMENT_METHOD_LABELS: Record<PaymentMethod, string> = {
  Cash: 'מזומן',
  Transfer: 'העברה בנקאית',
  Bit: 'Bit',
  Card: 'כרטיס אשראי',
}

export const OCCURRENCE_LABELS: Record<SeriesOccurrenceState, string> = {
  Available: 'פנוי',
  Conflict: 'תפוס',
  Past: 'עבר',
}

export const COURT_AREA_LABELS: Record<CourtArea, string> = {
  Full: 'מגרש מלא',
  HalfA: "חצי א' (ימין)",
  HalfB: "חצי ב' (שמאל)",
}

export const courtAreaLabel = (area: CourtArea): string => COURT_AREA_LABELS[area]

/** "מגרש 1" for a full court, "מגרש 1 · חצי א' (ימין)" for a half. */
export const courtWithArea = (courtName: string, area: CourtArea | undefined): string =>
  !area || area === 'Full' ? courtName : `${courtName} · ${COURT_AREA_LABELS[area]}`

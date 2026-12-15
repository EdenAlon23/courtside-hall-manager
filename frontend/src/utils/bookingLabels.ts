import type { BookingStatus, PaymentMethod, SeriesOccurrenceState } from '../models/booking'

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

import { useBookingPreview } from '../../hooks/useBookings'
import type { CreateBookingRequest } from '../../models/booking'
import { STATUS_LABELS } from '../../utils/bookingLabels'
import { formatShekels } from '../../utils/currency'
import { PriceNote } from '../BookingSlotFields'
import { t } from '../../i18n'

interface BookingPriceProps {
  /** Null while the form does not describe a booking yet (a date half typed). */
  request: CreateBookingRequest | null
  /** While saving, the booking's own hours can come back as taken; after an error, the message above the form says what is wrong. */
  hidesTaken: boolean
}

/** The price before booking, from the server. Only information: without an answer the form works the same. */
export function BookingPrice({ request, hidesTaken }: BookingPriceProps) {
  const { data, isPlaceholderData } = useBookingPreview(request)
  const isTaken = data && !data.isAvailable && !hidesTaken && !isPlaceholderData
  return (
    <div aria-live="polite" className="space-y-1">
      {data ? (
        <p className={`font-display text-lg font-bold transition-opacity ${isPlaceholderData ? 'opacity-60' : ''}`}>
          {t('מחיר: {price}', { price: formatShekels(data.price) })}
        </p>
      ) : (
        <PriceNote />
      )}
      {data?.initialStatus === 'Pending' ? (
        <p className="text-xs text-slate-600">{t('ההזמנה תיכנס כ{status} עד אישור מנהל האולם.', { status: STATUS_LABELS.Pending })}</p>
      ) : null}
      {isTaken ? <p className="text-sm font-semibold text-amber-900">{t('המגרש תפוס בזמן הזה.')}</p> : null}
    </div>
  )
}

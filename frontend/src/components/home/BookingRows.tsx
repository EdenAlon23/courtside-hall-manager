import type { Booking } from '../../models/booking'
import { STATUS_LABELS, STATUS_STYLES } from '../../utils/bookingLabels'
import { timeRangeOf } from '../../utils/hallTime'
import { t } from '../../i18n'

/** Bookings as short lines, in the order given. `where` adds what the heading above them does not say. */
export function BookingRows({
  bookings,
  where,
  nameOf = (booking) => booking.teamName ?? t('הזמנה פרטית'),
}: {
  bookings: Booking[]
  where: (booking: Booking) => string | null
  nameOf?: (booking: Booking) => string
}) {
  return (
    <ul className="divide-y divide-slate-200 rounded-2xl bg-white px-3 ring-1 ring-slate-200">
      {bookings.map((booking) => (
        <li key={booking.id} className="flex items-center gap-3 py-2.5 text-sm">
          <span aria-hidden="true" className="h-8 w-1 shrink-0 rounded-full" style={{ backgroundColor: booking.teamColor ?? '#94a3b8' }} />
          <span className="min-w-0 flex-1">
            <span className="block font-bold tabular-nums">{timeRangeOf(booking.startLocal, booking.endLocal)}</span>
            <span className="block truncate text-slate-600">
              {[nameOf(booking), where(booking)].filter(Boolean).join(' · ')}
            </span>
          </span>
          <span className={`shrink-0 rounded-full px-2 py-0.5 text-xs font-semibold ${STATUS_STYLES[booking.status]}`}>
            {STATUS_LABELS[booking.status]}
          </span>
        </li>
      ))}
    </ul>
  )
}

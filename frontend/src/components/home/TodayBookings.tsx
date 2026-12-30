import type { Booking } from '../../models/booking'
import { STATUS_LABELS, STATUS_STYLES, courtAreaLabel, courtWithArea } from '../../utils/bookingLabels'
import { groupByCourt } from '../../utils/home'
import { timeRangeOf } from '../../utils/hallTime'
import { HomeEmpty, HomeSection } from './HomeSection'
import { t } from '../../i18n'

/** Today's bookings, in time order. The admin sees them grouped by court. */
export function TodayBookings({ bookings, byCourt = false }: { bookings: Booking[]; byCourt?: boolean }) {
  return (
    <HomeSection title={t('ההזמנות של היום')} link={{ to: '/bookings', label: t('לכל ההזמנות') }}>
      {bookings.length === 0 ? (
        <HomeEmpty text={t('אין הזמנות היום.')} action={{ to: '/calendar', label: t('הזמנת מגרש') }} />
      ) : byCourt ? (
        <div className="grid gap-3 sm:grid-cols-[repeat(auto-fit,minmax(15rem,1fr))]">
          {groupByCourt(bookings).map((group) => (
            <div key={group.courtId} className="space-y-2">
              <h3 className="text-sm font-bold text-slate-700">{group.courtName}</h3>
              <BookingRows bookings={group.bookings} where={(b) => (b.area === 'Full' ? null : courtAreaLabel(b.area))} />
            </div>
          ))}
        </div>
      ) : (
        <BookingRows bookings={bookings} where={(b) => courtWithArea(b.courtName, b.area)} />
      )}
    </HomeSection>
  )
}

function BookingRows({ bookings, where }: { bookings: Booking[]; where: (booking: Booking) => string | null }) {
  return (
    <ul className="divide-y divide-slate-200 rounded-2xl bg-white px-3 ring-1 ring-slate-200">
      {bookings.map((booking) => (
        <li key={booking.id} className="flex items-center gap-3 py-2.5 text-sm">
          <span aria-hidden="true" className="h-8 w-1 shrink-0 rounded-full" style={{ backgroundColor: booking.teamColor ?? '#94a3b8' }} />
          <span className="min-w-0 flex-1">
            <span className="block font-bold tabular-nums">{timeRangeOf(booking.startLocal, booking.endLocal)}</span>
            <span className="block truncate text-slate-600">
              {[booking.teamName ?? t('הזמנה פרטית'), where(booking)].filter(Boolean).join(' · ')}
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

import type { Booking } from '../../models/booking'
import { NEW_BOOKING_PATH } from '../../utils/bookingDraft'
import { courtAreaLabel, courtWithArea } from '../../utils/bookingLabels'
import { groupByCourt } from '../../utils/home'
import { BookingRows } from './BookingRows'
import { HomeEmpty, HomeSection } from './HomeSection'
import { t } from '../../i18n'

/** Today's bookings, in time order. The admin sees them grouped by court. */
export function TodayBookings({ bookings, byCourt = false }: { bookings: Booking[]; byCourt?: boolean }) {
  return (
    <HomeSection title={t('ההזמנות של היום')} link={{ to: '/bookings', label: t('לכל ההזמנות') }}>
      {bookings.length === 0 ? (
        <HomeEmpty text={t('אין הזמנות היום.')} action={{ to: NEW_BOOKING_PATH, label: t('הזמנת מגרש') }} />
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

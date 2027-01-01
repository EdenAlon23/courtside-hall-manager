import { useState } from 'react'
import { useBookingsInDays } from '../../hooks/useBookings'
import { NEW_BOOKING_PATH } from '../../utils/bookingDraft'
import { courtWithArea } from '../../utils/bookingLabels'
import { dateOf, formatDayHeading, todayInHall } from '../../utils/hallTime'
import { nextBookings } from '../../utils/home'
import { BallLoader } from '../BallLoader'
import { BookingRows } from './BookingRows'
import { HomeEmpty, HomeSection } from './HomeSection'
import { t } from '../../i18n'

const DAYS = 60

/** A player's next court bookings. */
export function NextBookings() {
  const [now] = useState(() => Date.now())
  const bookings = useBookingsInDays(todayInHall(), DAYS)
  const next = nextBookings(bookings.data ?? [], now)

  return (
    <HomeSection title={t('ההזמנות הבאות שלך')} link={{ to: '/bookings', label: t('לכל ההזמנות') }}>
      {bookings.isPending ? (
        <BallLoader label={t('טוען הזמנות…')} />
      ) : bookings.isError ? (
        <p role="alert" className="text-sm text-red-700">
          {t('לא הצלחנו לטעון את ההזמנות.')}
        </p>
      ) : next.length === 0 ? (
        <HomeEmpty text={t('אין הזמנות ב-{days} הימים הקרובים.', { days: DAYS })} action={{ to: NEW_BOOKING_PATH, label: t('הזמנת מגרש') }} />
      ) : (
        <BookingRows bookings={next} nameOf={(b) => formatDayHeading(dateOf(b.startLocal))} where={(b) => courtWithArea(b.courtName, b.area)} />
      )}
    </HomeSection>
  )
}

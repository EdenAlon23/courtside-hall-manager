import type { Booking } from '../models/booking'
import { STATUS_LABELS, STATUS_STYLES, courtWithArea } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { dateOf, formatDayHeading, timeOf, timeRangeOf } from '../utils/hallTime'
import { Button } from './Button'
import { ShareActions } from './ExternalLinks'
import { t } from '../i18n'

interface BookingCardProps {
  booking: Booking
  isAdmin: boolean
  /** Captured once by the page (render must stay pure): a booking that started can no longer be moved. */
  now: number
  isApproving?: boolean
  onMove: (booking: Booking) => void
  onCancel: (booking: Booking) => void
  onApprove: (booking: Booking) => void
  onReject: (booking: Booking) => void
  onPay: (booking: Booking) => void
}

export function BookingCard({ booking, isAdmin, now, isApproving = false, onMove, onCancel, onApprove, onReject, onPay }: BookingCardProps) {
  const outstanding = booking.price - booking.paidAmount
  // A request is charged only once it is approved; a cancelled booking only when it was cancelled late.
  const isChargeable = booking.status === 'Cancelled' ? booking.isLateCancellation : booking.status !== 'Pending'
  const isActive = booking.status === 'Confirmed' || booking.status === 'Pending'
  const canDecide = isAdmin && booking.status === 'Pending'
  const canPay = isAdmin && isChargeable && outstanding > 0
  const canMove = booking.canEdit && isActive && Date.parse(booking.startUtc) > now
  const court = courtWithArea(booking.courtName, booking.area)

  return (
    <li id={`booking-${booking.id}`} tabIndex={-1} className="relative card overflow-hidden rounded-2xl p-3 ps-4 shadow-sm ring-1 ring-slate-200">
      <span aria-hidden="true" className="absolute inset-y-3 start-1.5 w-1 rounded-full" style={{ backgroundColor: booking.teamColor ?? '#94a3b8' }} />
      <div className="flex flex-wrap items-center justify-between gap-x-2">
        <p className="font-bold">
          <span className="tabular-nums">{timeRangeOf(booking.startLocal, booking.endLocal)}</span> · {court}
        </p>
        <p className="flex items-center gap-1.5 text-xs font-semibold">
          {booking.isLateCancellation ? <span className="rounded-full bg-red-100 px-2 py-0.5 text-red-800">{t('ביטול מאוחר')}</span> : null}
          <span className={`rounded-full px-2 py-0.5 ${STATUS_STYLES[booking.status]}`}>{STATUS_LABELS[booking.status]}</span>
        </p>
      </div>
      <div className="flex items-baseline justify-between gap-2 text-sm">
        <p className="min-w-0 truncate text-slate-600">
          {booking.teamName ?? t('הזמנה פרטית')} · {t('הוזמן ע"י {name}', { name: booking.bookedByName })}
          {booking.seriesId ? t(' · קבועה') : ''}
        </p>
        <p className="shrink-0 text-slate-700">
          {formatShekels(booking.price)}
          {booking.paidAmount > 0 ? ` · ${t('שולם {amount}', { amount: formatShekels(booking.paidAmount) })}` : ''}
        </p>
      </div>
      {isActive || canPay || booking.canEdit ? (
        <div className="flex flex-wrap items-center gap-1.5 pt-2">
          {canDecide ? (
            <>
              <Button size="sm" isLoading={isApproving} onClick={() => onApprove(booking)}>
                {t('אישור')}
              </Button>
              <Button variant="secondary" size="sm" onClick={() => onReject(booking)}>
                {t('דחייה')}
              </Button>
            </>
          ) : null}
          {canPay ? (
            <Button variant="secondary" size="sm" onClick={() => onPay(booking)}>
              {t('רישום תשלום')}
            </Button>
          ) : null}
          {canMove ? (
            <Button variant="secondary" size="sm" onClick={() => onMove(booking)}>
              {t('שינוי מועד')}
            </Button>
          ) : null}
          {booking.canEdit ? (
            <Button variant="quietDanger" size="sm" onClick={() => onCancel(booking)}>
              {t('ביטול')}
            </Button>
          ) : null}
          {isActive ? (
            <ShareActions
              compact={canDecide || canPay}
              entry={{
                id: booking.id,
                title: `🏀 ${booking.teamName ?? t('משחק')} · ${court}`,
                startUtc: booking.startUtc,
                endUtc: booking.endUtc,
              }}
              place={court}
              heading={t('{team} באולם', { team: booking.teamName ?? t('משחק') })}
              when={`${formatDayHeading(dateOf(booking.startLocal))} · ${timeOf(booking.startLocal)}–${timeOf(booking.endLocal)}`}
            />
          ) : null}
        </div>
      ) : null}
    </li>
  )
}

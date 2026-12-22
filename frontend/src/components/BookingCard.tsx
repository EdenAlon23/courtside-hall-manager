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
  onCancel: (booking: Booking) => void
  onApprove: (booking: Booking) => void
  onReject: (booking: Booking) => void
  onPay: (booking: Booking) => void
}

export function BookingCard({ booking, isAdmin, onCancel, onApprove, onReject, onPay }: BookingCardProps) {
  const outstanding = booking.price - booking.paidAmount
  // A request is charged only once it is approved; a cancelled booking only when it was cancelled late.
  const isChargeable = booking.status === 'Cancelled' ? booking.isLateCancellation : booking.status !== 'Pending'

  return (
    <li className="flex flex-col gap-3 card rounded-2xl p-4 shadow-sm ring-1 ring-slate-200 sm:flex-row sm:items-center">
      <span
        aria-hidden="true"
        className="hidden h-12 w-1.5 rounded-full sm:block"
        style={{ backgroundColor: booking.teamColor ?? '#94a3b8' }}
      />
      <div className="min-w-0 flex-1 space-y-1">
        <p className="font-bold">
          <span className="tabular-nums">{timeRangeOf(booking.startLocal, booking.endLocal)}</span> ·{' '}
          {courtWithArea(booking.courtName, booking.area)}
        </p>
        <p className="truncate text-sm text-slate-600">
          {booking.teamName ?? t('הזמנה פרטית')} · {t('הוזמן ע"י {name}', { name: booking.bookedByName })}
          {booking.seriesId ? t(' · קבועה') : ''}
        </p>
        <p className="flex flex-wrap items-center gap-2 text-sm">
          <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${STATUS_STYLES[booking.status]}`}>
            {STATUS_LABELS[booking.status]}
          </span>
          {booking.isLateCancellation ? (
            <span className="rounded-full bg-red-100 px-2 py-0.5 text-xs font-semibold text-red-800">{t('ביטול מאוחר')}</span>
          ) : null}
          <span className="text-slate-700">
            {formatShekels(booking.price)}
            {booking.paidAmount > 0 ? ` · ${t('שולם {amount}', { amount: formatShekels(booking.paidAmount) })}` : ''}
          </span>
        </p>
        {booking.status === 'Confirmed' || booking.status === 'Pending' ? (
          <div className="pt-1">
            <ShareActions
              entry={{
                id: booking.id,
                title: `🏀 ${booking.teamName ?? t('משחק')} · ${courtWithArea(booking.courtName, booking.area)}`,
                startUtc: booking.startUtc,
                endUtc: booking.endUtc,
              }}
              place={courtWithArea(booking.courtName, booking.area)}
              heading={t('{team} באולם', { team: booking.teamName ?? t('משחק') })}
              when={`${formatDayHeading(dateOf(booking.startLocal))} · ${timeOf(booking.startLocal)}–${timeOf(booking.endLocal)}`}
            />
          </div>
        ) : null}
      </div>
      <div className="flex flex-wrap gap-2">
        {isAdmin && booking.status === 'Pending' ? (
          <>
            <Button className="min-h-9 py-1 text-sm" onClick={() => onApprove(booking)}>
              {t('אישור')}
            </Button>
            <Button variant="secondary" className="min-h-9 py-1 text-sm" onClick={() => onReject(booking)}>
              {t('דחייה')}
            </Button>
          </>
        ) : null}
        {isAdmin && isChargeable && outstanding > 0 ? (
          <Button variant="secondary" className="min-h-9 py-1 text-sm" onClick={() => onPay(booking)}>
            {t('רישום תשלום')}
          </Button>
        ) : null}
        {booking.canEdit ? (
          <Button variant="ghost" className="min-h-9 py-1 text-sm text-red-700" onClick={() => onCancel(booking)}>
            {t('ביטול')}
          </Button>
        ) : null}
      </div>
    </li>
  )
}

import { useMemo, useState } from 'react'
import { Link } from 'react-router'
import { BookingCard } from '../components/BookingCard'
import { CancelBookingDialog } from '../components/CancelBookingDialog'
import { PaymentDialog } from '../components/PaymentDialog'
import { useAuth } from '../hooks/useAuth'
import { useApproveBooking, useBookingsInRange, useCancelBooking, useRecordPayment, useRejectBooking } from '../hooks/useBookings'
import { useHallSettings } from '../hooks/useCourts'
import type { Booking, IsoDate } from '../models/booking'
import { addDays, dateOf, formatDayHeading, todayInHall, utcRangeAround } from '../utils/hallTime'
import { BallLoader } from '../components/BallLoader'
import { t } from '../i18n'

type Action = { kind: 'cancel' | 'reject' | 'pay'; booking: Booking }

const RANGES = [
  { key: 'upcoming', label: t('30 הימים הקרובים'), from: 0, days: 30 },
  { key: 'past', label: t('30 הימים האחרונים'), from: -30, days: 30 },
] as const

/** Coach: own and own-team bookings. Admin: everything, plus approve/reject and payments. */
export function BookingsPage() {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const [rangeKey, setRangeKey] = useState<(typeof RANGES)[number]['key']>('upcoming')
  const [action, setAction] = useState<Action | null>(null)
  const [showCancelled, setShowCancelled] = useState(false)

  const range = RANGES.find((r) => r.key === rangeKey) ?? RANGES[0]
  const from = addDays(todayInHall(), range.from)
  const { fromUtc, toUtc } = utcRangeAround(from, range.days)
  const bookings = useBookingsInRange(fromUtc, toUtc)
  const settings = useHallSettings()
  const cancel = useCancelBooking()
  const reject = useRejectBooking()
  const approve = useApproveBooking()
  const pay = useRecordPayment()

  const groups = useMemo(() => {
    const to = addDays(from, range.days)
    const map = new Map<IsoDate, Booking[]>()
    for (const booking of bookings.data ?? []) {
      const day = dateOf(booking.startLocal)
      if (day < from || day >= to || (!showCancelled && booking.status === 'Cancelled')) continue
      map.set(day, [...(map.get(day) ?? []), booking])
    }
    const days = [...map.entries()].sort(([a], [b]) => a.localeCompare(b))
    return rangeKey === 'past' ? days.reverse() : days
  }, [bookings.data, from, range.days, rangeKey, showCancelled])

  const shownCount = groups.reduce((sum, [, items]) => sum + items.length, 0)

  const open = (kind: Action['kind'], booking: Booking) => {
    cancel.reset()
    reject.reset()
    pay.reset()
    setAction({ kind, booking })
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-extrabold">{isAdmin ? t('כל ההזמנות') : t('ההזמנות שלי')}</h1>
        <Link to="/calendar" className="rounded-xl bg-brand-600 px-4 py-2.5 font-semibold text-snow hover:bg-brand-500">
          {t('הזמנה ביומן')}
        </Link>
      </div>

      <div className="flex flex-wrap items-center gap-2">
        {RANGES.map((r) => (
          <button
            key={r.key}
            type="button"
            aria-pressed={r.key === rangeKey}
            onClick={() => setRangeKey(r.key)}
            className={`min-h-11 rounded-full px-4 text-sm font-semibold ${r.key === rangeKey ? 'bg-brand-600 text-snow shadow-glow' : 'bg-white ring-1 ring-slate-300'}`}
          >
            {r.label}
          </button>
        ))}
        <label className="ms-auto flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            className="size-5 accent-brand-600"
            checked={showCancelled}
            onChange={(e) => setShowCancelled(e.target.checked)}
          />
          {t('הצגת מבוטלות')}
        </label>
      </div>

      {approve.error ? (
        <p role="alert" className="text-sm text-red-700">
          {t('האישור נכשל. ייתכן שההזמנה כבר טופלה.')}
        </p>
      ) : null}
      {bookings.isPending ? <BallLoader label={t('טוען הזמנות…')} /> : null}
      {bookings.isError ? (
        <p role="alert" className="text-red-700">
          {t('לא הצלחנו לטעון את ההזמנות.')}
        </p>
      ) : null}
      {/* Announces the result of changing the range or the "show cancelled" filter. */}
      <p role="status" className={shownCount === 0 ? 'text-slate-600' : 'sr-only'}>
        {!bookings.isSuccess ? '' : shownCount === 0 ? t('אין הזמנות בטווח הזה.') : t('{count} הזמנות', { count: shownCount })}
      </p>

      {groups.map(([day, items]) => (
        <section key={day} aria-labelledby={`day-${day}`} className="space-y-2">
          <h2 id={`day-${day}`} className="font-bold text-slate-700">
            {formatDayHeading(day)}
          </h2>
          <ul className="space-y-2">
            {items.map((booking) => (
              <BookingCard
                key={booking.id}
                booking={booking}
                isAdmin={isAdmin}
                onCancel={(b) => open('cancel', b)}
                onReject={(b) => open('reject', b)}
                onApprove={(b) => approve.mutate(b.id)}
                onPay={(b) => open('pay', b)}
              />
            ))}
          </ul>
        </section>
      ))}

      {action?.kind === 'cancel' ? (
        <CancelBookingDialog
          booking={action.booking}
          cancellationHours={settings.data?.cancellationHours ?? 24}
          isSaving={cancel.isPending}
          error={cancel.error}
          onConfirm={(reason) => cancel.mutate({ id: action.booking.id, reason }, { onSuccess: () => setAction(null) })}
          onClose={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'reject' ? (
        <CancelBookingDialog
          booking={action.booking}
          cancellationHours={0}
          title={t('דחיית בקשת הזמנה')}
          confirmLabel={t('דחייה')}
          isSaving={reject.isPending}
          error={reject.error}
          onConfirm={(reason) => reject.mutate({ id: action.booking.id, reason }, { onSuccess: () => setAction(null) })}
          onClose={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'pay' ? (
        <PaymentDialog
          title={`${t('תשלום')} · ${action.booking.courtName} ${formatDayHeading(dateOf(action.booking.startLocal))}`}
          outstanding={action.booking.price - action.booking.paidAmount}
          isSaving={pay.isPending}
          error={pay.error}
          onSubmit={(request) => pay.mutate({ id: action.booking.id, request }, { onSuccess: () => setAction(null) })}
          onClose={() => setAction(null)}
        />
      ) : null}
    </div>
  )
}

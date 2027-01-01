import { useEffect, useMemo, useState } from 'react'
import { BookCourtLink } from '../components/booking/BookCourtLink'
import { BookingCard } from '../components/BookingCard'
import { CancelBookingDialog } from '../components/CancelBookingDialog'
import { MoveBookingDialog } from '../components/MoveBookingDialog'
import { PaymentDialog } from '../components/PaymentDialog'
import { useAuth } from '../hooks/useAuth'
import {
  useApproveBooking,
  useBookingsInDays,
  useCancelBooking,
  useMoveBooking,
  useRecordPayment,
  useRejectBooking,
} from '../hooks/useBookings'
import { useCourts, useHallSettings } from '../hooks/useCourts'
import type { Booking, IsoDate } from '../models/booking'
import { addDays, dateOf, formatDayHeading, todayInHall } from '../utils/hallTime'
import { BallLoader } from '../components/BallLoader'
import { PageHeader } from '../components/PageHeader'
import { SuccessNotice } from '../components/SuccessNotice'
import { conflictMessage } from '../utils/apiErrors'
import { describeBooking, describeMoved } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { t } from '../i18n'

type Action = { kind: 'move' | 'cancel' | 'reject' | 'pay'; booking: Booking }

const PAST = { key: 'past', label: t('30 הימים האחרונים'), from: -30, days: 30 } as const
const STAFF_RANGES = [{ key: 'upcoming', label: t('30 הימים הקרובים'), from: 0, days: 30 }, PAST] as const
/** Everything ahead (the server takes bookings up to 366 days ahead): a player at the limit must find all of them here. */
const PLAYER_RANGES = [{ key: 'upcoming', label: t('ההזמנות הבאות'), from: 0, days: 368 }, PAST] as const

/** Player: their own bookings. Coach: own and own-team bookings. Admin: everything, plus approve/reject and payments. */
export function BookingsPage() {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const ranges = user?.role === 'Player' ? PLAYER_RANGES : STAFF_RANGES
  const [rangeKey, setRangeKey] = useState<'upcoming' | 'past'>('upcoming')
  const [action, setAction] = useState<Action | null>(null)
  const [showCancelled, setShowCancelled] = useState(false)

  const range = ranges.find((r) => r.key === rangeKey) ?? ranges[0]
  const from = addDays(todayInHall(), range.from)
  const bookings = useBookingsInDays(from, range.days)
  const settings = useHallSettings()
  const cancel = useCancelBooking()
  const reject = useRejectBooking()
  const approve = useApproveBooking()
  const pay = useRecordPayment()
  const move = useMoveBooking()
  const courts = useCourts(false)
  const [now] = useState(() => Date.now())
  /** The id gives every success its own banner, so two identical ones in a row are both announced. */
  const [notice, setNotice] = useState<{ id: number; message: string } | null>(null)
  const succeed = (message: string) => {
    setAction(null)
    setNotice((previous) => ({ id: (previous?.id ?? 0) + 1, message }))
  }

  /** The approve button disappears when it worked, so focus moves to the booking's card, or to its day if the card is gone too. */
  const [approved, setApproved] = useState<Booking | null>(null)
  useEffect(() => {
    if (!approved) return
    const card = document.getElementById(`booking-${approved.id}`)
    const isFocusElsewhere = document.activeElement !== document.body && !card?.contains(document.activeElement)
    if (!isFocusElsewhere) (card ?? document.getElementById(`day-${dateOf(approved.startLocal)}`))?.focus({ preventScroll: true })
  }, [approved])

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
    move.reset()
    approve.reset()
    setNotice(null)
    setAction({ kind, booking })
  }

  return (
    <div className="space-y-3 sm:space-y-5">
      <PageHeader
        title={isAdmin ? t('כל ההזמנות') : t('ההזמנות שלי')}
        actions={<BookCourtLink />}
      />

      {/* Sticky: the action is usually on a card far down the list. */}
      {notice ? (
        <div className="sticky top-18 z-10">
          <SuccessNotice key={notice.id} message={notice.message} onClose={() => setNotice(null)} />
        </div>
      ) : null}

      <div className="flex flex-wrap items-center gap-2">
        {ranges.map((r) => (
          <button
            key={r.key}
            type="button"
            aria-pressed={r.key === rangeKey}
            onClick={() => setRangeKey(r.key)}
            className={`min-h-10 rounded-full px-3 text-sm font-semibold ${r.key === rangeKey ? 'bg-brand-600 text-snow shadow-glow' : 'bg-white ring-1 ring-slate-300'}`}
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
          {conflictMessage(approve.error) ?? t('האישור נכשל. ייתכן שההזמנה כבר טופלה.')}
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
          <h2 id={`day-${day}`} tabIndex={-1} className="font-bold text-slate-700">
            {formatDayHeading(day)}
          </h2>
          <ul className="space-y-2">
            {items.map((booking) => (
              <BookingCard
                key={booking.id}
                booking={booking}
                isAdmin={isAdmin}
                now={now}
                isApproving={approve.isPending && approve.variables.id === booking.id}
                onMove={(b) => open('move', b)}
                onCancel={(b) => open('cancel', b)}
                onReject={(b) => open('reject', b)}
                onApprove={(b) => {
                  setNotice(null)
                  approve.mutate(b, {
                    onSuccess: (saved) => {
                      succeed(t('ההזמנה אושרה: {booking}.', { booking: describeBooking(saved) }))
                      setApproved(saved)
                    },
                  })
                }}
                onPay={(b) => open('pay', b)}
              />
            ))}
          </ul>
        </section>
      ))}

      {action?.kind === 'move' && courts.data && settings.data ? (
        <MoveBookingDialog
          booking={action.booking}
          courts={courts.data}
          settings={settings.data}
          isAdmin={isAdmin}
          isSaving={move.isPending}
          error={move.error}
          onSubmit={(request) => move.mutate({ id: action.booking.id, request }, { onSuccess: (saved) => succeed(describeMoved(saved)) })}
          onClose={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'cancel' ? (
        <CancelBookingDialog
          booking={action.booking}
          cancellationHours={settings.data?.cancellationHours ?? 24}
          isSaving={cancel.isPending}
          error={cancel.error}
          onConfirm={(reason) =>
            cancel.mutate(
              { id: action.booking.id, reason },
              {
                onSuccess: (saved) =>
                  succeed(
                    saved.isLateCancellation
                      ? t('ההזמנה בוטלה: {booking}. זה ביטול מאוחר, והתשלום עדיין נדרש.', { booking: describeBooking(saved) })
                      : t('ההזמנה בוטלה: {booking}.', { booking: describeBooking(saved) }),
                  ),
              },
            )
          }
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
          onConfirm={(reason) =>
            reject.mutate(
              { id: action.booking.id, reason },
              { onSuccess: (saved) => succeed(t('הבקשה נדחתה: {booking}.', { booking: describeBooking(saved) })) },
            )
          }
          onClose={() => setAction(null)}
        />
      ) : null}
      {action?.kind === 'pay' ? (
        <PaymentDialog
          title={`${t('תשלום')} · ${action.booking.courtName} ${formatDayHeading(dateOf(action.booking.startLocal))}`}
          outstanding={action.booking.price - action.booking.paidAmount}
          isSaving={pay.isPending}
          error={pay.error}
          onSubmit={(request) =>
            pay.mutate(
              { id: action.booking.id, request },
              {
                onSuccess: (payment) =>
                  succeed(
                    t('נרשם תשלום של {amount}: {booking}.', {
                      amount: formatShekels(payment.amount),
                      booking: describeBooking(action.booking),
                    }),
                  ),
              },
            )
          }
          onClose={() => setAction(null)}
        />
      ) : null}
    </div>
  )
}

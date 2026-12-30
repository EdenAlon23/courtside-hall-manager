import { useEffect, useMemo, useRef } from 'react'
import type { Booking, CourtArea, CourtAvailability } from '../models/booking'
import { courtAreaLabel, courtWithArea } from '../utils/bookingLabels'
import { buildCalendarRows, rowIndexAt, type CalendarRow } from '../utils/calendarRows'
import { nowInHall, timeOf, timeRangeOf } from '../utils/hallTime'
import { getLang, t } from '../i18n'

/** Half A is the right half of the court, so its cell goes on the right: first in RTL, second in LTR. */
const HALF_ORDER: Record<CourtArea, string> =
  getLang() === 'he' ? { Full: 'order-1', HalfA: 'order-1', HalfB: 'order-2' } : { Full: 'order-1', HalfA: 'order-2', HalfB: 'order-1' }

const bookingName = (booking: Booking) =>
  `${booking.teamName ?? booking.notes ?? t('הזמנה פרטית')}${booking.status === 'Pending' ? t(' · ממתין') : ''}`

interface CourtColumnProps {
  court: CourtAvailability
  bookings: Booking[]
  hiddenOnMobile: boolean
  /** Opens the booking form at a slot. Left out for people who cannot book: free slots are then plain text, not buttons. */
  onPick?: ((startTime: string, area?: CourtArea) => void) | undefined
  scrollToTime: string
}

/** One court's day, top to bottom. */
export function CourtColumn({ court, bookings, hiddenOnMobile, scrollToTime, onPick }: CourtColumnProps) {
  const listRef = useRef<HTMLDivElement>(null)
  const rows = useMemo(() => buildCalendarRows(court.slots, bookings, nowInHall()), [court.slots, bookings])
  // A merged row may start before the time we want, so scroll to the row that contains it.
  const target = rows[rowIndexAt(rows, scrollToTime)]
  const targetTime = target ? timeOf(target.startLocal) : null

  // With nothing to book, no row can take focus, and the keyboard could not scroll the list.
  const hasButtons =
    onPick !== undefined && rows.some((row) => row.kind === 'slot' && (row.slot.isAvailable || row.slot.halfAAvailable || row.slot.halfBAvailable))

  useEffect(() => {
    const list = listRef.current
    const row = list?.querySelector<HTMLElement>(`[data-time="${targetTime}"]`)
    if (list && row) list.scrollTop = row.offsetTop // the scroller is `relative`, so offsetTop is measured from it
  }, [targetTime, court.slots, hiddenOnMobile])

  return (
    <section
      id={`court-${court.courtId}`}
      aria-label={court.courtName}
      className={`card scroll-mt-2 rounded-2xl p-3 shadow-sm ring-1 ring-slate-200 ${hiddenOnMobile ? 'hidden sm:block' : ''}`}
    >
      <h3 className="mb-2 hidden font-bold sm:block">{court.courtName}</h3>
      <div
        ref={listRef}
        className="relative max-h-[60vh] overflow-y-auto p-0.5"
        {...(hasButtons ? {} : { tabIndex: 0, role: 'group', 'aria-label': t('שעות היום: {court}', { court: court.courtName }) })}
      >
        <ul className="space-y-1">
          {rows.map((row) => (
            <li key={row.startLocal} data-time={timeOf(row.startLocal)}>
              <RowContent row={row} onPick={onPick} />
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}

function RowContent({ row, onPick }: { row: CalendarRow; onPick: CourtColumnProps['onPick'] }) {
  if (row.kind === 'closed') {
    return (
      <p className="px-2 py-1 text-xs text-slate-500">
        <span className="tabular-nums">{timeRangeOf(row.startLocal, row.endLocal)}</span> · {row.isPast ? t('עבר') : t('לא זמין')}
      </p>
    )
  }
  if (row.kind === 'booking') return <BookingBlock booking={row.booking} slotCount={row.slotCount} />

  const time = timeOf(row.startLocal)
  if (!row.slot.isAvailable || row.bookings.length > 0) return <HalfCourtRow row={row} onPick={onPick} />
  const content = (
    <>
      <span className="w-11 tabular-nums">{time}</span>
      <span className="text-emerald-700">{onPick ? t('פנוי · להזמנה') : t('פנוי')}</span>
    </>
  )
  if (!onPick) return <p className="flex min-h-8 items-center gap-2 px-2 text-sm">{content}</p>
  return (
    <button
      type="button"
      onClick={() => onPick(time)}
      className="flex min-h-9 w-full items-center gap-2 rounded-lg px-2 text-start text-sm ring-1 ring-emerald-200/70 transition hover:bg-emerald-50 hover:ring-emerald-700/60 focus-visible:ring-2 focus-visible:ring-brand-500"
    >
      {content}
    </button>
  )
}

/** A whole-court booking as one block. Longer bookings are taller, so the length is visible at a glance. */
function BookingBlock({ booking, slotCount }: { booking: Booking; slotCount: number }) {
  return (
    <div
      className="flex flex-col justify-center rounded-lg px-3 py-1.5 text-sm text-snow shadow-[inset_0_1px_0_rgb(255_255_255/0.15)]"
      style={{ backgroundColor: booking.teamColor ?? '#475569', minHeight: `${Math.max(2.75, slotCount * 1.25)}rem` }}
    >
      {/* The dark label keeps white text readable on every team color. */}
      <span className="max-w-full self-start truncate rounded bg-night/70 px-1.5 font-semibold">{bookingName(booking)}</span>
      <span className="mt-0.5 self-start rounded bg-night/70 px-1.5 text-xs tabular-nums">{timeRangeOf(booking.startLocal, booking.endLocal)}</span>
    </div>
  )
}

/** A slot where the halves differ: the booking(s) we may see, and the free half. */
function HalfCourtRow({ row, onPick }: { row: Extract<CalendarRow, { kind: 'slot' }>; onPick: CourtColumnProps['onPick'] }) {
  const { slot, bookings } = row
  const time = timeOf(row.startLocal)
  const freeHalf: CourtArea | null = slot.isAvailable ? null : slot.halfAAvailable ? 'HalfA' : slot.halfBAvailable ? 'HalfB' : null
  // Halves taken by bookings this user can't see (another coach's) still show as taken, without a name.
  const hiddenHalves = (['HalfA', 'HalfB'] as const).filter((half) => {
    const isFree = half === 'HalfA' ? slot.halfAAvailable : slot.halfBAvailable
    const isBooked = (half === 'HalfA' ? slot.halfABooked : slot.halfBBooked) ?? true
    return !isFree && isBooked && !bookings.some((b) => b.area === half)
  })
  const freeClass = freeHalf ? `${HALF_ORDER[freeHalf]} flex flex-1 items-center rounded-lg px-2 text-start` : ''

  return (
    <div className="flex min-h-9 items-stretch gap-1 text-sm">
      <span className="flex w-11 shrink-0 items-center tabular-nums text-slate-500">{time}</span>
      {bookings.map((booking) => (
        <span
          key={booking.id}
          className={`flex min-w-0 flex-1 items-center rounded-lg px-2 text-snow shadow-[inset_0_1px_0_rgb(255_255_255/0.15)] ${HALF_ORDER[booking.area]}`}
          style={{ backgroundColor: booking.teamColor ?? '#475569' }}
          title={courtWithArea(booking.teamName ?? t('הזמנה פרטית'), booking.area)}
        >
          {booking.startLocal === slot.startLocal ? (
            <span className="truncate rounded bg-night/70 px-1.5 font-semibold">½ {bookingName(booking)}</span>
          ) : (
            <span className="sr-only">{t('{name} (המשך)', { name: bookingName(booking) })}</span>
          )}
          <HalfAt half={booking.area} time={time} />
        </span>
      ))}
      {hiddenHalves.map((half) => (
        <span key={half} className={`flex flex-1 items-center rounded-lg bg-slate-100 px-2 text-slate-500 ${HALF_ORDER[half]}`}>
          {t('½ תפוס')}
          <HalfAt half={half} time={time} />
        </span>
      ))}
      {freeHalf && onPick ? (
        <button
          type="button"
          onClick={() => onPick(time, freeHalf)}
          className={`${freeClass} ring-1 ring-emerald-200/70 transition hover:bg-emerald-50 hover:ring-emerald-700/60 focus-visible:ring-2 focus-visible:ring-brand-500`}
        >
          <span className="truncate text-emerald-700">{t('½ פנוי · להזמנה')}</span>
          <HalfAt half={freeHalf} time={time} />
        </button>
      ) : null}
      {freeHalf && !onPick ? (
        <span className={`${freeClass} text-emerald-700`}>
          <span>{t('½ פנוי')}</span>
          <HalfAt half={freeHalf} time={time} />
        </span>
      ) : null}
    </div>
  )
}

/** Which half and when, for screen readers: on the screen the position of the cell says it. */
function HalfAt({ half, time }: { half: CourtArea; time: string }) {
  return <span className="sr-only">{`, ${courtAreaLabel(half)}, ${time}`}</span>
}

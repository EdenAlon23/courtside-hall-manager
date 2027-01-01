import { useEffect, useMemo, useRef, type ReactNode } from 'react'
import type { SlotPicker } from '../hooks/useSlotSelection'
import type { Booking, CourtArea, CourtAvailability } from '../models/booking'
import { bookingName, courtAreaLabel, courtWithArea } from '../utils/bookingLabels'
import { buildCalendarRows, rowIndexAt, type CalendarRow } from '../utils/calendarRows'
import { nowInHall, timeOf, timeRangeOf } from '../utils/hallTime'
import { Icon } from './Icon'
import { getLang, t } from '../i18n'

/** Half A is the right half of the court, so its cell goes on the right: first in RTL, second in LTR. */
const HALF_ORDER: Record<CourtArea, string> =
  getLang() === 'he' ? { Full: 'order-1', HalfA: 'order-1', HalfB: 'order-2' } : { Full: 'order-1', HalfA: 'order-2', HalfB: 'order-1' }

const labelOf = (booking: Booking, isPlayer: boolean) => `${bookingName(booking, isPlayer)}${booking.status === 'Pending' ? t(' · ממתין') : ''}`

interface CourtColumnProps {
  court: CourtAvailability
  bookings: Booking[]
  hiddenOnMobile: boolean
  /** A player's own bookings are named "my booking". */
  isPlayer?: boolean
  picker: SlotPicker
  scrollToTime: string
}

/** One court's day, top to bottom. */
export function CourtColumn({ court, bookings, hiddenOnMobile, scrollToTime, isPlayer = false, picker }: CourtColumnProps) {
  const listRef = useRef<HTMLDivElement>(null)
  const rows = useMemo(() => buildCalendarRows(court.slots, bookings, nowInHall()), [court.slots, bookings])
  // A merged row may start before the time we want, so scroll to the row that contains it.
  const target = rows[rowIndexAt(rows, scrollToTime)]
  const targetTime = target ? timeOf(target.startLocal) : null

  // With nothing free, no row can take focus, and the keyboard could not scroll the list.
  const hasButtons = rows.some((row) => row.kind === 'slot' && (row.slot.isAvailable || row.slot.halfAAvailable || row.slot.halfBAvailable))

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
              <RowContent row={row} court={court} isPlayer={isPlayer} picker={picker} />
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}

interface RowProps<TRow extends CalendarRow = CalendarRow> {
  row: TRow
  court: CourtAvailability
  isPlayer: boolean
  picker: SlotPicker
}

function RowContent({ row, court, isPlayer, picker }: RowProps) {
  if (row.kind === 'closed') {
    return (
      <p className="px-2 py-1 text-xs text-slate-500">
        <span className="tabular-nums">{timeRangeOf(row.startLocal, row.endLocal)}</span> · {row.isPast ? t('עבר') : t('לא זמין')}
      </p>
    )
  }
  if (row.kind === 'booking') return <BookingBlock name={labelOf(row.booking, isPlayer)} booking={row.booking} slotCount={row.slotCount} />

  const time = timeOf(row.startLocal)
  if (!row.slot.isAvailable || row.bookings.length > 0) return <HalfCourtRow row={row} court={court} isPlayer={isPlayer} picker={picker} />
  return (
    <SlotButton court={court} time={time} picker={picker} className="w-full">
      <span className="w-11 tabular-nums">{time}</span>
    </SlotButton>
  )
}

interface SlotButtonProps {
  court: CourtAvailability
  time: string
  /** Set where only this half is free. */
  half?: CourtArea
  picker: SlotPicker
  className: string
  children?: ReactNode
}

/** A free hour. Selected is said three ways: `aria-pressed`, a check mark with a word, and the color. */
function SlotButton({ court, time, half, picker, className, children }: SlotButtonProps) {
  const isSelected = picker.isSelected(court, time)
  const canPress = picker.canPress(court, time)
  return (
    <button
      type="button"
      data-slot={`${court.courtId} ${time}`}
      aria-pressed={isSelected}
      // Not the native `disabled`: the hour can become usable as the end of a range, and keyboard focus should not skip it.
      aria-disabled={!canPress || undefined}
      onClick={() => picker.press(court, time)}
      className={`flex min-h-9 scroll-mb-40 items-center gap-2 rounded-lg px-2 text-start text-sm ring-1 transition focus-visible:ring-2 focus-visible:ring-brand-500 ${
        isSelected
          ? 'bg-brand-100 font-semibold ring-brand-500'
          : canPress
            ? 'ring-emerald-200/70 hover:bg-emerald-50 hover:ring-emerald-700/60'
            : 'cursor-not-allowed text-slate-500 ring-slate-200'
      } ${className}`}
    >
      {children}
      <span className={`min-w-0 flex-1 truncate ${isSelected ? 'text-brand-300' : canPress ? 'text-emerald-700' : ''}`}>
        {half ? t('½ פנוי') : t('פנוי')}
        {canPress ? '' : ` · ${t('קצר מדי להתחלה')}`}
        {isSelected ? <span aria-hidden="true"> · {t('נבחר')}</span> : null}
      </span>
      {isSelected ? <Icon name="check" className="size-4 text-brand-300" /> : null}
      {half ? <HalfAt half={half} time={time} /> : null}
    </button>
  )
}

/** A whole-court booking as one block. Longer bookings are taller, so the length is visible at a glance. */
function BookingBlock({ name, booking, slotCount }: { name: string; booking: Booking; slotCount: number }) {
  return (
    <div
      className="flex flex-col justify-center rounded-lg px-3 py-1.5 text-sm text-snow shadow-[inset_0_1px_0_rgb(255_255_255/0.15)]"
      style={{ backgroundColor: booking.teamColor ?? '#475569', minHeight: `${Math.max(2.75, slotCount * 1.25)}rem` }}
    >
      {/* The dark label keeps white text readable on every team color. */}
      <span className="max-w-full self-start truncate rounded bg-night/70 px-1.5 font-semibold">{name}</span>
      <span className="mt-0.5 self-start rounded bg-night/70 px-1.5 text-xs tabular-nums">{timeRangeOf(booking.startLocal, booking.endLocal)}</span>
    </div>
  )
}

/** A slot where the halves differ: the booking(s) we may see, and the free half. */
function HalfCourtRow({ row, court, isPlayer, picker }: RowProps<Extract<CalendarRow, { kind: 'slot' }>>) {
  const { slot, bookings } = row
  const time = timeOf(row.startLocal)
  const freeHalf: CourtArea | null = slot.isAvailable ? null : slot.halfAAvailable ? 'HalfA' : slot.halfBAvailable ? 'HalfB' : null
  // Halves taken by bookings this user can't see (another coach's) still show as taken, without a name.
  const hiddenHalves = (['HalfA', 'HalfB'] as const).filter((half) => {
    const isFree = half === 'HalfA' ? slot.halfAAvailable : slot.halfBAvailable
    const isBooked = (half === 'HalfA' ? slot.halfABooked : slot.halfBBooked) ?? true
    return !isFree && isBooked && !bookings.some((b) => b.area === half)
  })

  return (
    <div className="flex min-h-9 items-stretch gap-1 text-sm">
      <span className="flex w-11 shrink-0 items-center tabular-nums text-slate-500">{time}</span>
      {bookings.map((booking) => (
        <span
          key={booking.id}
          className={`flex min-w-0 flex-1 items-center rounded-lg px-2 text-snow shadow-[inset_0_1px_0_rgb(255_255_255/0.15)] ${HALF_ORDER[booking.area]}`}
          style={{ backgroundColor: booking.teamColor ?? '#475569' }}
          title={courtWithArea(bookingName(booking, isPlayer), booking.area)}
        >
          {booking.startLocal === slot.startLocal ? (
            <span className="truncate rounded bg-night/70 px-1.5 font-semibold">½ {labelOf(booking, isPlayer)}</span>
          ) : (
            <span className="sr-only">{t('{name} (המשך)', { name: labelOf(booking, isPlayer) })}</span>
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
      {freeHalf ? <SlotButton court={court} time={time} half={freeHalf} picker={picker} className={`min-w-0 flex-1 ${HALF_ORDER[freeHalf]}`} /> : null}
    </div>
  )
}

/** Which half and when, for screen readers: on the screen the position of the cell says it. */
function HalfAt({ half, time }: { half: CourtArea; time: string }) {
  return <span className="sr-only">{`, ${courtAreaLabel(half)}, ${time}`}</span>
}

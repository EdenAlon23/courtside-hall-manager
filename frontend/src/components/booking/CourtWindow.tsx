import { useState } from 'react'
import { useNavigate } from 'react-router'
import type { BookingFlow } from '../../hooks/useBookingFlow'
import { useAvailability } from '../../hooks/useBookings'
import { useSlotSelection, type SlotPicker } from '../../hooks/useSlotSelection'
import type { CourtAvailability, IsoDate } from '../../models/booking'
import { draftFromSelection } from '../../utils/bookingDraft'
import { courtAreaLabel } from '../../utils/bookingLabels'
import { summarizeCourtDay, type FreeStart } from '../../utils/courtSummary'
import { formatDayHeading, formatDuration, timeRange, todayInHall } from '../../utils/hallTime'
import { BallLoader } from '../BallLoader'
import { Button } from '../Button'
import { DatePickerButton } from '../DatePickerButton'
import { DayStrip } from '../DayStrip'
import { Icon } from '../Icon'
import { Modal } from '../Modal'
import { SelectionBar, SelectionHint } from './SelectionBar'
import { t } from '../../i18n'

interface CourtWindowProps {
  court: { id: string; name: string }
  /** The day it opens on; the window has its own day picker. */
  date: IsoDate
  flow: BookingFlow
  /** Left out, the button goes to the calendar page. */
  onShowInCalendar?: (date: IsoDate) => void
  onClose: () => void
}

/** One court: pick a day, see its free hours, mark some and book them. The same on the calendar, the courts page and the hall map. */
export function CourtWindow({ court, date: initialDate, flow, onShowInCalendar, onClose }: CourtWindowProps) {
  const navigate = useNavigate()
  const [date, setDate] = useState(initialDate)
  const availability = useAvailability(date)
  const picker = useSlotSelection(date, availability.data)
  const day = availability.data?.courts.find((c) => c.courtId === court.id)

  const showInCalendar = () => {
    onClose()
    if (onShowInCalendar) onShowInCalendar(date)
    else void navigate(`/calendar?${new URLSearchParams({ court: court.id, date })}`)
  }

  return (
    <Modal title={court.name} onClose={onClose}>
      <div className="space-y-2">
        <div className="flex items-center justify-between gap-2">
          <p aria-live="polite" className="font-bold">
            {formatDayHeading(date)}
          </p>
          <DatePickerButton date={date} onChange={setDate} />
        </div>
        <DayStrip date={date} today={todayInHall()} onChange={setDate} />
      </div>

      {/* Always mounted, so that the result of changing the day is announced. */}
      <p role="status" className="sr-only">
        {availability.data ? dayResult(day, availability.data.slotMinutes) : ''}
      </p>
      {availability.isPending ? <BallLoader label={t('טוען זמינות…')} /> : null}
      {availability.isError ? (
        <p role="alert" className="text-red-700">
          {t('לא הצלחנו לטעון את הזמינות. נסו שוב בעוד רגע.')}
        </p>
      ) : null}
      {availability.data && !day ? <p className="text-sm text-slate-600">{t('המגרש הזה לא פתוח להזמנות.')}</p> : null}
      {day ? <FreeHours day={day} picker={picker} /> : null}

      <div className="flex flex-wrap justify-end gap-2">
        <Button variant="ghost" className="scroll-mb-32" onClick={onClose}>
          {t('סגירה')}
        </Button>
        <Button variant="secondary" className="scroll-mb-32" onClick={showInCalendar}>
          {t('הצגה ביומן')}
        </Button>
      </div>
      <SelectionBar
        picker={picker}
        placement="dialog"
        onBook={(selection) => {
          onClose()
          flow.open(draftFromSelection(selection))
        }}
      />
    </Modal>
  )
}

function dayResult(day: CourtAvailability | undefined, slotMinutes: number): string {
  if (!day) return t('המגרש הזה לא פתוח להזמנות.')
  const { fullFree, halfFree } = summarizeCourtDay(day)
  const count = fullFree + halfFree
  return count === 0 ? t('אין שעות פנויות ביום הזה. נסו יום אחר או מגרש אחר.') : t('זמן פנוי ביום הזה: {duration}', { duration: formatDuration(count * slotMinutes) })
}

/** The free windows of the day, each with its hours as buttons. */
function FreeHours({ day, picker }: { day: CourtAvailability; picker: SlotPicker }) {
  const { ranges, starts, halfFree } = summarizeCourtDay(day)
  if (ranges.length === 0) return <p className="text-sm text-slate-600">{t('אין שעות פנויות ביום הזה. נסו יום אחר או מגרש אחר.')}</p>
  const hasUnusable = starts.some((start) => !picker.canPress(day, start.time))

  return (
    <div className="space-y-3">
      <SelectionHint />
      {ranges.map((range) => {
        const label = `${timeRange(range.start, range.end)}${range.area === 'Full' ? '' : ` · ${courtAreaLabel(range.area)}`}`
        return (
          <section key={`${range.start}-${range.area}`} aria-label={t('פנוי {range}', { range: label })} className="space-y-1.5">
            <h3 className="text-sm font-semibold text-emerald-700">{t('פנוי {range}', { range: label })}</h3>
            <div className="grid grid-cols-4 gap-1.5 sm:grid-cols-6">
              {starts
                .filter((start) => start.area === range.area && start.time >= range.start && start.time < range.end)
                .map((start) => (
                  <HourButton key={start.time} day={day} start={start} picker={picker} />
                ))}
            </div>
          </section>
        )
      })}
      <div className="space-y-0.5 text-xs text-slate-500">
        {halfFree > 0 ? <p>{t('½ = רק חצי מהמגרש פנוי בשעה הזו.')}</p> : null}
        {hasUnusable ? <p>{t('קו על השעה = קצר מדי להתחיל בה, אבל אפשר לכלול אותה בטווח.')}</p> : null}
      </div>
    </div>
  )
}

function HourButton({ day, start, picker }: { day: CourtAvailability; start: FreeStart; picker: SlotPicker }) {
  const isSelected = picker.isSelected(day, start.time)
  const canPress = picker.canPress(day, start.time)
  return (
    <button
      type="button"
      data-slot={`${day.courtId} ${start.time}`}
      aria-pressed={isSelected}
      // Not the native `disabled`: the hour can become usable as the end of a range, and keyboard focus should not skip it.
      aria-disabled={!canPress || undefined}
      onClick={() => picker.press(day, start.time)}
      className={`relative min-h-11 scroll-mb-32 rounded-lg text-sm tabular-nums ring-1 transition ${
        isSelected
          ? 'bg-brand-600 font-bold text-snow ring-2 ring-brand-300'
          : canPress
            ? 'ring-emerald-200 hover:bg-emerald-50 hover:ring-emerald-700/60'
            : 'cursor-not-allowed text-slate-500 line-through ring-slate-200'
      }`}
    >
      {isSelected ? <Icon name="check" className="absolute top-0.5 end-0.5 size-3.5" /> : null}
      {start.area === 'Full' ? '' : <span aria-hidden="true">½ </span>}
      {start.time}
      {start.area === 'Full' ? null : <span className="sr-only">, {courtAreaLabel(start.area)}</span>}
      {canPress ? null : <span className="sr-only">, {t('קצר מדי להתחלה')}</span>}
    </button>
  )
}

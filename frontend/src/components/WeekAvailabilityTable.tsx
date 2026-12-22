import { useEffect, useRef, type ReactNode } from 'react'
import type { DayOfWeek, HourStatus, IsoDate, WeekAvailability } from '../models/booking'
import { dayOfWeek, formatDayHeading, formatShortDate, todayInHall } from '../utils/hallTime'
import { motionSafeScrollBehavior } from '../utils/motion'
import { t } from '../i18n'

/**
 * Plain functions, not a module-level lookup table: `t()` must run at render time so a language switch (which reloads
 * the page, see I18nProvider) shows the new language immediately, without stale strings computed at import time.
 */
function weekdayLabel(day: DayOfWeek): string {
  switch (day) {
    case 'Sunday':
      return t('ראשון')
    case 'Monday':
      return t('שני')
    case 'Tuesday':
      return t('שלישי')
    case 'Wednesday':
      return t('רביעי')
    case 'Thursday':
      return t('חמישי')
    case 'Friday':
      return t('שישי')
    case 'Saturday':
      return t('שבת')
  }
}

/**
 * A half-filled circle, drawn so it fills the same 1em box as the other (text) symbols: the Unicode "◐" character
 * renders much smaller than "✓"/"✕" in most fonts, which made `Partial` look like a lesser or unclear status.
 */
function PartialSymbol() {
  return (
    <svg viewBox="0 0 16 16" width="1em" height="1em" aria-hidden="true" focusable="false">
      <circle cx="8" cy="8" r="6.25" fill="none" stroke="currentColor" strokeWidth="1.5" />
      <path d="M8 1.75a6.25 6.25 0 0 0 0 12.5Z" fill="currentColor" />
    </svg>
  )
}

/** Not by color alone: every status also has its own symbol and screen-reader text (see the legend below the table). */
function statusInfo(status: HourStatus): { symbol: ReactNode; label: string; cellClass: string } {
  switch (status) {
    case 'Free':
      return { symbol: '✓', label: t('פנוי'), cellClass: 'bg-emerald-50 text-emerald-800 ring-emerald-200 hover:bg-emerald-100' }
    case 'Partial':
      return { symbol: <PartialSymbol />, label: t('חלקי'), cellClass: 'bg-amber-50 text-amber-800 ring-amber-200 hover:bg-amber-100' }
    case 'Taken':
      return { symbol: '✕', label: t('תפוס'), cellClass: 'bg-slate-200 text-slate-700 ring-slate-300' }
    case 'Unavailable':
      return { symbol: '–', label: t('עבר / סגור'), cellClass: 'bg-slate-50 text-slate-400 ring-slate-200' }
  }
}

const STATUS_ORDER: HourStatus[] = ['Free', 'Partial', 'Taken', 'Unavailable']

interface WeekAvailabilityTableProps {
  week: WeekAvailability
  /** Opens the day view for that date (same court). Called from a `Free`/`Partial` cell or a day header. */
  onOpenDay: (date: IsoDate) => void
}

/** A real table: weekdays as column headers, hall hours as row headers, so a screen reader announces both per cell. */
export function WeekAvailabilityTable({ week, onOpenDay }: WeekAvailabilityTableProps) {
  const hours = week.days[0]?.hours.map((h) => h.hour) ?? []
  const scrollRef = useRef<HTMLDivElement>(null)

  // On a phone the table scrolls sideways; when today is in the shown week, start scrolled to its column.
  useEffect(() => {
    const today = todayInHall()
    if (!week.days.some((day) => day.date === today)) return
    const container = scrollRef.current
    const column = container?.querySelector<HTMLElement>(`[data-date="${today}"]`)
    column?.scrollIntoView({ behavior: motionSafeScrollBehavior(), inline: 'center', block: 'nearest' })
  }, [week])

  return (
    <div className="space-y-3">
      <div ref={scrollRef} className="card -mx-4 overflow-x-auto rounded-none ring-1 ring-slate-200 sm:mx-0 sm:rounded-2xl">
        <table className="w-full min-w-[40rem] border-collapse text-sm">
          <caption className="sr-only">
            {t('זמינות {court} לשבוע {range}', { court: week.courtName, range: formatDayHeading(week.start) })}
          </caption>
          <thead>
            <tr>
              {/* Stays visible while the table scrolls sideways: stuck to the inline-start edge, with an opaque
                  background so the scrolled-past columns never show through underneath it. */}
              <th scope="col" className="sticky start-0 z-10 bg-white p-2 text-start font-medium text-slate-500">
                {t('שעה')}
              </th>
              {week.days.map((day) => (
                <th key={day.date} scope="col" data-date={day.date} className="p-0.5 font-medium text-slate-600">
                  <button
                    type="button"
                    onClick={() => onOpenDay(day.date)}
                    className="flex min-h-11 w-full flex-col items-center justify-center rounded-lg px-1 py-1.5 text-center transition hover:bg-brand-50 focus-visible:ring-2 focus-visible:ring-brand-500"
                  >
                    <span className="font-bold">{weekdayLabel(dayOfWeek(day.date))}</span>
                    <span className="text-xs tabular-nums text-slate-500">{formatShortDate(day.date)}</span>
                  </button>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {hours.map((hour, rowIndex) => (
              <tr key={hour} className="border-t border-slate-100">
                <th scope="row" className="sticky start-0 z-10 bg-white p-2 text-start font-medium tabular-nums text-slate-600">
                  {String(hour).padStart(2, '0')}:00
                </th>
                {week.days.map((day) => {
                  const status = day.hours[rowIndex]?.status ?? 'Unavailable'
                  const info = statusInfo(status)
                  const canOpen = status === 'Free' || status === 'Partial'
                  return (
                    <td key={day.date} className="p-1 text-center">
                      {canOpen ? (
                        <button
                          type="button"
                          onClick={() => onOpenDay(day.date)}
                          className={`flex min-h-9 w-full min-w-9 items-center justify-center rounded-lg text-base ring-1 transition focus-visible:ring-2 focus-visible:ring-brand-500 ${info.cellClass}`}
                        >
                          <span aria-hidden="true">{info.symbol}</span>
                          <span className="sr-only">{info.label}</span>
                        </button>
                      ) : (
                        <span
                          className={`flex min-h-9 w-full min-w-9 items-center justify-center rounded-lg text-base ring-1 ${info.cellClass} ${status === 'Unavailable' ? 'opacity-70' : ''}`}
                        >
                          <span aria-hidden="true">{info.symbol}</span>
                          <span className="sr-only">{info.label}</span>
                        </span>
                      )}
                    </td>
                  )
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <ul className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-slate-600" aria-label={t('מקרא')}>
        {STATUS_ORDER.map((status) => (
          <li key={status} className="flex items-center gap-1.5">
            <span aria-hidden="true" className={`flex size-5 items-center justify-center rounded ring-1 ${statusInfo(status).cellClass}`}>
              {statusInfo(status).symbol}
            </span>
            {statusInfo(status).label}
          </li>
        ))}
      </ul>
    </div>
  )
}

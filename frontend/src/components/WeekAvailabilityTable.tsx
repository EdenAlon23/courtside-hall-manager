import type { DayOfWeek, HourStatus, IsoDate, WeekAvailability } from '../models/booking'
import { dayOfWeek, formatDayHeading, formatShortDate } from '../utils/hallTime'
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

/** Not by color alone: every status also has its own symbol and screen-reader text (see the legend below the table). */
function statusInfo(status: HourStatus): { symbol: string; label: string; cellClass: string } {
  switch (status) {
    case 'Free':
      return { symbol: '✓', label: t('פנוי'), cellClass: 'bg-emerald-50 text-emerald-800 ring-emerald-200 hover:bg-emerald-100' }
    case 'Partial':
      return { symbol: '◐', label: t('חלקי'), cellClass: 'bg-amber-50 text-amber-800 ring-amber-200 hover:bg-amber-100' }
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

  return (
    <div className="space-y-3">
      <div className="card -mx-4 overflow-x-auto rounded-none ring-1 ring-slate-200 sm:mx-0 sm:rounded-2xl">
        <table className="w-full min-w-[40rem] border-collapse text-sm">
          <caption className="sr-only">
            {t('זמינות {court} לשבוע {range}', { court: week.courtName, range: formatDayHeading(week.start) })}
          </caption>
          <thead>
            <tr>
              <th scope="col" className="sticky start-0 z-10 bg-white p-2 text-start font-medium text-slate-500">
                {t('שעה')}
              </th>
              {week.days.map((day) => (
                <th key={day.date} scope="col" className="p-0.5 font-medium text-slate-600">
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

import { useEffect, useRef } from 'react'
import type { IsoDate } from '../models/booking'
import { formatDayHeading, formatWeekday, stripDates } from '../utils/hallTime'
import { t } from '../i18n'

interface DayStripProps {
  date: IsoDate
  today: IsoDate
  onChange: (date: IsoDate) => void
}

/** 14 days to tap, in one row that scrolls sideways by itself. Today is written out, so it is not marked by color alone. */
export function DayStrip({ date, today, onChange }: DayStripProps) {
  const stripRef = useRef<HTMLUListElement>(null)
  const dates = stripDates(date, today)
  /** Set by the "today" button, which disappears once today is in the strip. */
  const isFocusMoving = useRef(false)

  // Centers the selected day by moving only the strip: scrollIntoView would also move the page.
  useEffect(() => {
    const strip = stripRef.current
    const selected = strip?.querySelector<HTMLElement>('[aria-current="date"]')
    if (!strip || !selected) return
    const stripBox = strip.getBoundingClientRect()
    const box = selected.getBoundingClientRect()
    if (isFocusMoving.current) selected.focus({ preventScroll: true })
    isFocusMoving.current = false
    strip.scrollLeft += box.left + box.width / 2 - (stripBox.left + stripBox.width / 2)
  }, [date])

  return (
    <div className="flex items-stretch gap-2">
      {dates.includes(today) ? null : (
        <button
          type="button"
          onClick={() => {
            isFocusMoving.current = true
            onChange(today)
          }}
          className="shrink-0 rounded-xl bg-white px-3 text-sm font-semibold ring-1 ring-slate-300 hover:ring-brand-500/60"
        >
          {t('היום')}
        </button>
      )}
      <ul ref={stripRef} aria-label={t('בחירת יום')} className="relative flex min-w-0 flex-1 gap-1.5 overflow-x-auto p-1 [scrollbar-width:none]">
        {dates.map((day) => {
          const isToday = day === today
          return (
            <li key={day} className="shrink-0 sm:flex-1">
              <button
                type="button"
                aria-current={day === date ? 'date' : undefined}
                aria-label={isToday ? t('היום, {day}', { day: formatDayHeading(day) }) : formatDayHeading(day)}
                onClick={() => onChange(day)}
                className="flex min-h-12 w-full min-w-11 flex-col items-center justify-center rounded-xl px-1.5 text-slate-600 ring-1 ring-slate-200 transition hover:ring-brand-500/60 aria-[current=date]:bg-brand-600 aria-[current=date]:text-snow aria-[current=date]:ring-2 aria-[current=date]:ring-brand-300"
              >
                <span className={`text-xs ${isToday ? 'font-bold underline underline-offset-2' : ''}`}>{isToday ? t('היום') : formatWeekday(day)}</span>
                <span className="font-bold tabular-nums">{Number(day.slice(8))}</span>
              </button>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

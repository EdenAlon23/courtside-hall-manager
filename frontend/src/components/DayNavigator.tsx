import type { IsoDate } from '../models/booking'
import { addDays, formatDayHeading, todayInHall } from '../utils/hallTime'
import { Button } from './Button'

interface DayNavigatorProps {
  date: IsoDate
  onChange: (date: IsoDate) => void
}

/** Prev / today / next plus a native date picker. In RTL the "previous" arrow points right. */
export function DayNavigator({ date, onChange }: DayNavigatorProps) {
  const today = todayInHall()
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button variant="secondary" aria-label="היום הקודם" className="px-3" onClick={() => onChange(addDays(date, -1))}>
        ›
      </Button>
      <h2 className="min-w-40 text-center text-lg font-bold" aria-live="polite">
        {formatDayHeading(date)}
      </h2>
      <Button variant="secondary" aria-label="היום הבא" className="px-3" onClick={() => onChange(addDays(date, 1))}>
        ‹
      </Button>
      {date !== today ? (
        <Button variant="ghost" onClick={() => onChange(today)}>
          היום
        </Button>
      ) : null}
      <label className="ms-auto text-sm">
        <span className="sr-only">בחירת תאריך</span>
        <input
          type="date"
          value={date}
          onChange={(e) => e.target.value && onChange(e.target.value)}
          className="rounded-xl border border-slate-300 bg-white px-3 py-2"
        />
      </label>
    </div>
  )
}

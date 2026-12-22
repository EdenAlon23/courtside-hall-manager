import type { IsoDate } from '../models/booking'
import { addDays, formatWeekRange, startOfWeek, todayInHall } from '../utils/hallTime'
import { Button } from './Button'
import { t } from '../i18n'

interface WeekNavigatorProps {
  /** The Sunday that starts the shown week. */
  start: IsoDate
  onChange: (start: IsoDate) => void
}

/** Prev / this week / next week, plus the date range as text (the week view's equivalent of DayNavigator). */
export function WeekNavigator({ start, onChange }: WeekNavigatorProps) {
  const thisWeek = startOfWeek(todayInHall())
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Button variant="secondary" aria-label={t('השבוע הקודם')} className="px-3" onClick={() => onChange(addDays(start, -7))}>
        <span aria-hidden="true" className="inline-block rtl:rotate-180">
          ‹
        </span>
      </Button>
      <h2 className="min-w-48 text-center text-lg font-bold" aria-live="polite">
        {formatWeekRange(start)}
      </h2>
      <Button variant="secondary" aria-label={t('השבוע הבא')} className="px-3" onClick={() => onChange(addDays(start, 7))}>
        <span aria-hidden="true" className="inline-block rtl:rotate-180">
          ›
        </span>
      </Button>
      {start !== thisWeek ? (
        <Button variant="ghost" onClick={() => onChange(thisWeek)}>
          {t('השבוע הזה')}
        </Button>
      ) : null}
    </div>
  )
}

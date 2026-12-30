import type { IsoDate } from '../models/booking'
import { addDays, formatWeekRange, startOfWeek, todayInHall } from '../utils/hallTime'
import { Button } from './Button'
import { Icon } from './Icon'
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
      {/* The arrows and the range never separate; only "this week" may go to a second line. */}
      <div className="flex w-full items-center gap-1.5 sm:w-auto">
        <Button variant="secondary" aria-label={t('השבוע הקודם')} className="w-10 shrink-0 px-0" onClick={() => onChange(addDays(start, -7))}>
          <Icon name="chevronStart" className="size-4 rtl:rotate-180" />
        </Button>
        <h2 className="min-w-0 flex-1 text-center font-bold text-balance sm:flex-none sm:px-3 sm:text-lg" aria-live="polite">
          {formatWeekRange(start)}
        </h2>
        <Button variant="secondary" aria-label={t('השבוע הבא')} className="w-10 shrink-0 px-0" onClick={() => onChange(addDays(start, 7))}>
          <Icon name="chevronEnd" className="size-4 rtl:rotate-180" />
        </Button>
      </div>
      {start !== thisWeek ? (
        <Button variant="ghost" size="sm" onClick={() => onChange(thisWeek)}>
          {t('השבוע הזה')}
        </Button>
      ) : null}
    </div>
  )
}

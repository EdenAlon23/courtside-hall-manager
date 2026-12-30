import type { IsoDate } from '../models/booking'
import { addDays, formatDayHeading, todayInHall } from '../utils/hallTime'
import { Button } from './Button'
import { DatePickerButton } from './DatePickerButton'
import { DayStrip } from './DayStrip'
import { Icon } from './Icon'
import { t } from '../i18n'

interface DayNavigatorProps {
  date: IsoDate
  onChange: (date: IsoDate) => void
}

/** Previous day, the date, next day and a date picker on one line, with a strip of 14 days below. */
export function DayNavigator({ date, onChange }: DayNavigatorProps) {
  return (
    <div className="space-y-2">
      <div className="flex items-center gap-1.5">
        <Button variant="secondary" aria-label={t('היום הקודם')} className="w-10 shrink-0 px-0" onClick={() => onChange(addDays(date, -1))}>
          {/* The chevrons point "back" and "forward" in reading direction: mirrored in RTL. */}
          <Icon name="chevronStart" className="size-4 rtl:rotate-180" />
        </Button>
        <h2 className="min-w-0 flex-1 text-center text-sm font-bold whitespace-nowrap min-[380px]:text-base sm:flex-none sm:px-3 sm:text-lg" aria-live="polite">
          {formatDayHeading(date)}
        </h2>
        <Button variant="secondary" aria-label={t('היום הבא')} className="w-10 shrink-0 px-0" onClick={() => onChange(addDays(date, 1))}>
          <Icon name="chevronEnd" className="size-4 rtl:rotate-180" />
        </Button>
        <DatePickerButton date={date} onChange={onChange} />
      </div>
      <DayStrip date={date} today={todayInHall()} onChange={onChange} />
    </div>
  )
}

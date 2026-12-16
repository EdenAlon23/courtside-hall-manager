import { useHolidays } from '../hooks/useCourts'
import type { IsoDate } from '../models/booking'
import { addDays } from '../utils/hallTime'
import { t } from '../i18n'

/**
 * Israeli holidays on the shown day (from Hebcal, through our API). One request per month shown, so paging through days
 * doesn't refetch. Renders nothing on an ordinary day or if Hebcal is unreachable.
 */
export function HolidayBadges({ date }: { date: IsoDate }) {
  const monthStart = `${date.slice(0, 7)}-01`
  const { data } = useHolidays(monthStart, addDays(monthStart, 41))
  const today = data?.filter((h) => h.date === date) ?? []
  if (today.length === 0) return null
  const isYomTov = today.some((h) => h.isYomTov)

  return (
    <div role="note" className="flex flex-wrap items-center gap-2 text-sm">
      {today.map((h) => (
        <span key={h.title} className="rounded-full bg-amber-100 px-3 py-1 font-semibold text-amber-900 ring-1 ring-amber-300">
          <span aria-hidden="true">✡️ </span>
          {h.title}
        </span>
      ))}
      {isYomTov ? <span className="text-amber-800">{t('יום חג: ייתכן שהאולם סגור או פועל בשעות מקוצרות.')}</span> : null}
    </div>
  )
}

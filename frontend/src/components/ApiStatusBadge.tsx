import { useApiStatus } from '../hooks/useApiStatus'
import { formatHallDateTime } from '../utils/dateFormat'
import { t } from '../i18n'

/** Small status pill. Pure presentation: data comes from the useApiStatus hook. */
export function ApiStatusBadge() {
  const { data, isPending, isError } = useApiStatus()

  if (isPending) {
    return (
      <p role="status" className="inline-flex items-center gap-2 rounded-full bg-amber-100 px-4 py-2 text-sm text-amber-900">
        <span className="size-2 animate-pulse rounded-full bg-amber-500" aria-hidden="true" />
        {t('מעיר את השרת… זה יכול לקחת עד דקה בפעם הראשונה')}
      </p>
    )
  }

  if (isError) {
    return (
      <p role="alert" className="inline-flex items-center gap-2 rounded-full bg-red-100 px-4 py-2 text-sm text-red-900">
        <span className="size-2 rounded-full bg-red-500" aria-hidden="true" />
        {t('השרת לא זמין כרגע. נסו לרענן בעוד רגע.')}
      </p>
    )
  }

  return (
    <p role="status" className="inline-flex items-center gap-2 rounded-full bg-emerald-100 px-4 py-2 text-sm text-emerald-900">
      <span className="size-2 rounded-full bg-emerald-500" aria-hidden="true" />
      {t('השרת מחובר · גרסה {version}', { version: data.version })} · {formatHallDateTime(data.hallLocalTime)}
    </p>
  )
}

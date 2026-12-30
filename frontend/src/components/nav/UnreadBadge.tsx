import { t } from '../../i18n'

/** The number of unread messages on a navigation item, with a full sentence for screen readers. */
export function UnreadBadge({ count, className = '' }: { count: number; className?: string }) {
  if (count <= 0) return null
  return (
    <>
      <span
        aria-hidden="true"
        className={`grid min-w-5 place-items-center rounded-full bg-brand-600 px-1 text-xs leading-5 font-bold text-snow tabular-nums ${className}`}
      >
        {count > 99 ? '99+' : count}
      </span>
      <span className="sr-only">{count === 1 ? t(' (הודעה אחת שלא נקראה)') : t(' ({count} הודעות שלא נקראו)', { count })}</span>
    </>
  )
}

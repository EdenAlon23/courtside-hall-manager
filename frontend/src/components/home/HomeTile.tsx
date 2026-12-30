import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { Icon, type IconName } from '../Icon'
import { t } from '../../i18n'

interface HomeTileProps {
  to: string
  icon: IconName
  value: string | number
  label: string
  hint?: string | undefined
  /** Something is waiting for this person: highlighted, and says so in words. */
  needsAction?: boolean
}

/** One number that matters today, linking to the page where it is handled. */
export function HomeTile({ to, icon, value, label, hint, needsAction = false }: HomeTileProps) {
  return (
    <li>
      <Link
        to={to}
        className={`flex h-full min-h-24 flex-col gap-1 rounded-2xl p-4 ring-1 transition hover:ring-brand-500/60 ${needsAction ? 'bg-amber-50 ring-2 ring-amber-200' : 'bg-white ring-slate-200'}`}
      >
        <span className="flex items-center justify-between gap-2">
          <span className={`font-display text-2xl font-black tabular-nums ${needsAction ? 'text-amber-800' : 'text-slate-900'}`}>{value}</span>
          <Icon name={icon} className={`size-5 ${needsAction ? 'text-amber-800' : 'text-slate-500'}`} />
        </span>
        <span className="text-sm font-semibold text-slate-700">{label}</span>
        {hint ? <span className="text-xs text-slate-500">{hint}</span> : null}
        {needsAction ? (
          <span className="mt-auto flex items-center gap-1 text-xs font-bold text-amber-800">
            <Icon name="alert" className="size-4" />
            {t('מחכה לטיפול')}
          </span>
        ) : null}
      </Link>
    </li>
  )
}

export function HomeTiles({ label, children }: { label: string; children: ReactNode }) {
  return (
    <ul aria-label={label} className="grid grid-cols-2 gap-3 lg:grid-cols-4">
      {children}
    </ul>
  )
}

import { Basketball } from './Basketball'
import { t } from '../i18n'
/** Loading state: a small bouncing basketball with its shadow. Under reduced motion it is a still ball with the label. */
export function BallLoader({ label = t('טוען…') }: { label?: string }) {
  return (
    <div role="status" className="flex items-center gap-3 py-2 text-sm text-slate-500">
      <span aria-hidden="true" className="ball-loader relative inline-flex h-9 w-6 flex-col items-center justify-end">
        <BallIcon className="ball size-5" />
        <span className="ball-shadow mt-0.5 h-1 w-5 rounded-full bg-night" />
      </span>
      {label}
    </div>
  )
}

/** The Courtside ball: the shaded basketball, kept under this name for the logo, loaders and markers. */
export function BallIcon({ className = '' }: { className?: string }) {
  return <Basketball className={className} />
}

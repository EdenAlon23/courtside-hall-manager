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

/** The Courtside ball, drawn inline so it can be animated and needs no extra request. */
export function BallIcon({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 64 64" className={className} aria-hidden="true">
      <circle cx="32" cy="32" r="30" fill="#F97316" />
      <g fill="none" stroke="#1c0d04" strokeWidth="3.5" strokeLinecap="round">
        <circle cx="32" cy="32" r="30" />
        <path d="M2 32h60M32 2v60M11 11c10 10 10 32 0 42M53 11c-10 10-10 32 0 42" />
      </g>
    </svg>
  )
}

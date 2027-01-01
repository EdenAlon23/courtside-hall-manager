import { BallIcon } from './BallLoader'
import { t } from '../i18n'

interface SuccessNoticeProps {
  message: string
  /** The parent already is a live region. */
  isInLiveRegion?: boolean
  onClose: () => void
}

/**
 * Confirmation banner with a "swish": the ball drops through a small hoop, then the hoop pulses green.
 * The text is in a live region, so the result is announced even when animations are off.
 */
export function SuccessNotice({ message, isInLiveRegion = false, onClose }: SuccessNoticeProps) {
  return (
    <div
      role={isInLiveRegion ? undefined : 'status'}
      className="flex animate-pop items-center gap-3 rounded-2xl bg-emerald-50 px-4 py-3 text-sm text-emerald-900 ring-1 ring-emerald-200"
    >
      <span aria-hidden="true" className="relative grid size-10 shrink-0 place-items-center">
        <BallIcon className="absolute top-0 size-4 animate-swish" />
        <span className="mt-4 h-2.5 w-7 animate-pulse-ring rounded-full border-2 border-brand-500 border-t-transparent" />
      </span>
      <span className="flex-1">{message}</span>
      <button type="button" className="text-emerald-700 underline" onClick={onClose}>
        {t('סגירה')}
      </button>
    </div>
  )
}

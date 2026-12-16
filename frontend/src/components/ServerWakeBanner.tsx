import { useSlowServer } from '../hooks/useSlowServer'
import { BallIcon } from './BallLoader'
import { t } from '../i18n'

/**
 * Shown only while a request is slow. On the free hosting plan that almost always means the API is booting after
 * an idle period, so we say so instead of leaving the user staring at a spinner.
 */
export function ServerWakeBanner() {
  const slow = useSlowServer()
  if (!slow) return null
  return (
    <div role="status" aria-live="polite" className="fixed inset-x-0 top-16 z-50 flex justify-center px-4">
      <div className="card flex max-w-md items-center gap-3 rounded-2xl px-4 py-3 text-sm shadow-glow">
        <BallIcon className="ball size-6 shrink-0 animate-bounce-ball" />
        <p>
          <span className="font-semibold">{t('השרת מתעורר…')}</span> {t('אחרי זמן ללא פעילות הוא עולה מחדש, וזה לוקח עד דקה. הבקשה תמשיך לבד.')}
        </p>
      </div>
    </div>
  )
}

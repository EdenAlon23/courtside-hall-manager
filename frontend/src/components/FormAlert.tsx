import { ApiError, isEndpointMissing } from '../services/apiClient'
import { conflictMessage } from '../utils/apiErrors'
import { t } from '../i18n'

const STATUS_MESSAGES: Partial<Record<number, string>> = {
  401: t('המייל או הסיסמה שגויים.'),
  403: t('אין הרשאה לפעולה הזו.'),
  409: t('כבר קיים פריט עם הפרטים האלה.'),
  423: t('החשבון ננעל זמנית אחרי כמה ניסיונות כושלים. נסו שוב בעוד 15 דקות.'),
  429: t('יותר מדי ניסיונות. נסו שוב בעוד דקה.'),
}

function messageFor(error: unknown): string {
  if (!(error instanceof ApiError)) return t('אין חיבור לשרת. נסו שוב בעוד רגע.')
  return conflictMessage(error) ?? STATUS_MESSAGES[error.status] ?? t('משהו השתבש. נסו שוב.')
}

/** Turns an API error into a short Hebrew message for the top of a form. */
export function FormAlert({ error, message }: { error: unknown; /** The server's own words, where they are known to fit. */ message?: string | null }) {
  if (!error) return null
  if (isEndpointMissing(error)) {
    return (
      <p role="status" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
        {t('🏀 בקרוב: האפשרות הזו מוכנה, ותיפתח בעדכון הבא של השרת.')}
      </p>
    )
  }
  return (
    <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
      {message ?? messageFor(error)}
    </p>
  )
}

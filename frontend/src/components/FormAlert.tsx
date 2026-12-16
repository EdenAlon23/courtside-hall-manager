import { ApiError } from '../services/apiClient'
import { t } from '../i18n'

const STATUS_MESSAGES: Partial<Record<number, string>> = {
  401: t('המייל או הסיסמה שגויים.'),
  403: t('אין הרשאה לפעולה הזו.'),
  409: t('כבר קיים פריט עם הפרטים האלה.'),
  423: t('החשבון ננעל זמנית אחרי כמה ניסיונות כושלים. נסו שוב בעוד 15 דקות.'),
  429: t('יותר מדי ניסיונות. נסו שוב בעוד דקה.'),
}

/** Turns an API error into a short Hebrew message for the top of a form. */
export function FormAlert({ error }: { error: unknown }) {
  if (!error) return null
  const message =
    error instanceof ApiError ? (STATUS_MESSAGES[error.status] ?? t('משהו השתבש. נסו שוב.')) : t('אין חיבור לשרת. נסו שוב בעוד רגע.')
  return (
    <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
      {message}
    </p>
  )
}

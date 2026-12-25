import { ApiError, isEndpointMissing } from '../services/apiClient'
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
  // A 409 has many causes (a taken name, the last admin, a team without a coach). Only the server knows which, and it
  // answers in the page's language.
  if (error.status === 409 && error.problem.title) return error.problem.title
  return STATUS_MESSAGES[error.status] ?? t('משהו השתבש. נסו שוב.')
}

/** Turns an API error into a short Hebrew message for the top of a form. */
export function FormAlert({ error }: { error: unknown }) {
  if (!error) return null
  if (isEndpointMissing(error)) {
    return (
      <p role="status" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
        {t('🏀 בקרוב: האפשרות הזו מוכנה, ותיפתח בעדכון הבא של השרת.')}
      </p>
    )
  }
  const message = messageFor(error)
  return (
    <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
      {message}
    </p>
  )
}

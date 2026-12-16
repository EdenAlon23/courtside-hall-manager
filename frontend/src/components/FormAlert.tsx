import { ApiError } from '../services/apiClient'

const STATUS_MESSAGES: Partial<Record<number, string>> = {
  401: 'המייל או הסיסמה שגויים.',
  403: 'אין הרשאה לפעולה הזו.',
  409: 'כבר קיים פריט עם הפרטים האלה.',
  423: 'החשבון ננעל זמנית אחרי כמה ניסיונות כושלים. נסו שוב בעוד 15 דקות.',
  429: 'יותר מדי ניסיונות. נסו שוב בעוד דקה.',
}

/** Turns an API error into a short Hebrew message for the top of a form. */
export function FormAlert({ error }: { error: unknown }) {
  if (!error) return null
  const message =
    error instanceof ApiError ? (STATUS_MESSAGES[error.status] ?? 'משהו השתבש. נסו שוב.') : 'אין חיבור לשרת. נסו שוב בעוד רגע.'
  return (
    <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
      {message}
    </p>
  )
}

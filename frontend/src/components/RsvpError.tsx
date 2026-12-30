import { conflictMessage } from '../utils/apiErrors'
import { t } from '../i18n'

/** Shown after the server refused an answer and the choice rolled back. */
export function RsvpError({ error }: { error: unknown }) {
  if (!error) return null
  return (
    <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
      {conflictMessage(error) ?? t('לא הצלחנו לשמור את התשובה. ייתכן שהאירוע כבר התחיל או בוטל.')}
    </p>
  )
}

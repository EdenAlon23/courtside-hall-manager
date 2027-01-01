import { Link } from 'react-router'
import type { BookingAlternative } from '../models/booking'
import { ApiError } from '../services/apiClient'
import { refusalMessage } from '../utils/apiErrors'
import { getBookingAlternatives } from '../utils/bookingConflict'
import { courtWithArea } from '../utils/bookingLabels'
import { timeRangeOf } from '../utils/hallTime'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { t } from '../i18n'

interface BookingErrorAlertProps {
  error: unknown
  /** Where signing in again leads back to, when the session has ended. */
  loginFrom: string
  onPickAlternative: (alternative: BookingAlternative) => void
}

/** Why a booking or a move was refused. A taken slot comes with the server's free alternatives as one-tap buttons. */
export function BookingErrorAlert({ error, loginFrom, onPickAlternative }: BookingErrorAlertProps) {
  if (error instanceof ApiError && error.status === 401) {
    return (
      <p role="alert" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
        {t('החיבור הסתיים והפרטים לא נשמרו.')}{' '}
        <Link to="/login" state={{ from: loginFrom }} className="font-semibold underline">
          {t('התחברו שוב כדי להמשיך')}
        </Link>
      </p>
    )
  }

  const alternatives = getBookingAlternatives(error)
  if (alternatives) {
    return (
      <div role="alert" className="space-y-2 rounded-xl bg-amber-50 p-4 text-sm text-amber-950 ring-1 ring-amber-200">
        <p className="font-semibold">{t('המגרש תפוס בשעות שנבחרו.')}</p>
        {alternatives.length > 0 ? (
          <>
            <p>{t('אפשר לבחור חלופה פנויה:')}</p>
            <ul className="flex flex-wrap gap-2">
              {alternatives.map((alt) => (
                <li key={`${alt.courtId}-${alt.startLocal}-${alt.area}`}>
                  <Button variant="secondary" size="sm" onClick={(event) => {
                      // This list disappears once the new request is sent, so focus moves to a button that stays.
                      event.currentTarget.closest('form')?.querySelector<HTMLButtonElement>('button[type="submit"]')?.focus()
                      onPickAlternative(alt)
                    }}>
                    {courtWithArea(alt.courtName, alt.area)} · {timeRangeOf(alt.startLocal, alt.endLocal)}
                  </Button>
                </li>
              ))}
            </ul>
          </>
        ) : (
          <p>{t('אין חלופה פנויה באותו יום. נסו תאריך אחר.')}</p>
        )}
      </div>
    )
  }

  // The hall rules (opening hours, grid, past, whole-court only) are checked by the server, which explains them in the page's language.
  const reasons = error instanceof ApiError && error.status === 400 ? Object.values(error.fieldErrors).flat() : []
  if (reasons.length > 0) {
    return (
      <div role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
        {reasons.map((reason) => (
          <p key={reason}>{reason}</p>
        ))}
      </div>
    )
  }
  return <FormAlert error={error} message={refusalMessage(error)} />
}

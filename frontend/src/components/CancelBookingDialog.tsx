import { useState } from 'react'
import type { Booking } from '../models/booking'
import { dateOf, formatDayHeading, timeRangeOf } from '../utils/hallTime'
import { refusalMessage } from '../utils/apiErrors'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { courtWithArea } from '../utils/bookingLabels'
import { t } from '../i18n'

interface CancelBookingDialogProps {
  booking: Booking
  cancellationHours: number
  title?: string
  confirmLabel?: string
  isSaving: boolean
  error: unknown
  onConfirm: (reason: string | null) => void
  onClose: () => void
}

/** In-app confirmation (not window.confirm) so it is styled, accessible and explains the late-cancellation rule (BR-07). */
export function CancelBookingDialog(props: CancelBookingDialogProps) {
  const { booking, cancellationHours, title = t('ביטול הזמנה'), confirmLabel = t('ביטול ההזמנה'), isSaving, error, onConfirm, onClose } = props
  const [reason, setReason] = useState('')
  // Evaluated once when the dialog opens (Date.now is impure, so it must not run on every render).
  const [isLate] = useState(
    () => booking.status === 'Confirmed' && (new Date(booking.startUtc).getTime() - Date.now()) / 3_600_000 < cancellationHours,
  )

  return (
    <Modal title={title} onClose={onClose}>
      <div className="space-y-4">
        <p>
          {courtWithArea(booking.courtName, booking.area)} · {formatDayHeading(dateOf(booking.startLocal))} ·{' '}
          {timeRangeOf(booking.startLocal, booking.endLocal)}
        </p>
        {isLate ? (
          <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-950 ring-1 ring-amber-200">
            {t('נשארו פחות מ-{hours} שעות עד תחילת ההזמנה, ולכן הביטול יסומן כביטול מאוחר והתשלום עדיין יידרש.', { hours: cancellationHours })}
          </p>
        ) : null}
        <FormAlert error={error} message={refusalMessage(error)} />
        <FormField label={t('סיבה (לא חובה)')} maxLength={300} value={reason} onChange={(e) => setReason(e.target.value)} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            {t('חזרה')}
          </Button>
          <Button variant="danger" isLoading={isSaving} onClick={() => onConfirm(reason.trim() || null)}>
            {confirmLabel}
          </Button>
        </div>
      </div>
    </Modal>
  )
}

import { useState } from 'react'
import { useBookingForm } from '../hooks/useBookingForm'
import { useAvailability } from '../hooks/useBookings'
import type { Booking, BookingAlternative, MoveBookingRequest } from '../models/booking'
import type { Court, HallSettings } from '../models/court'
import type { BookingForm } from '../schemas/bookingSchemas'
import { courtWithArea } from '../utils/bookingLabels'
import { withoutBooking } from '../utils/courtAreas'
import {
  buildDurations,
  buildStartTimes,
  dateOf,
  formatDayHeading,
  isIsoDate,
  minutesBetween,
  timeOf,
  timeRangeOf,
  toLocalDateTime,
} from '../utils/hallTime'
import { MAX_BOOKING_MINUTES } from '../utils/slotSelection'
import { BookingErrorAlert } from './BookingErrorAlert'
import { BookingSlotFields, PriceNote } from './BookingSlotFields'
import { Button } from './Button'
import { Modal } from './Modal'
import { t } from '../i18n'

interface MoveBookingDialogProps {
  booking: Booking
  courts: Court[]
  settings: HallSettings
  isAdmin: boolean
  isSaving: boolean
  error: unknown
  onSubmit: (request: MoveBookingRequest) => void
  onClose: () => void
}

/** Keeps the booking's current value selectable even if the hall rules no longer offer it. */
const withCurrent = <T,>(options: T[], current: T): T[] => (options.includes(current) ? options : [...options, current].sort((a, b) => (a < b ? -1 : 1)))

/** Moves a booking to another time, court, length or area (docs/api-contracts/move-booking.md). */
export function MoveBookingDialog({ booking, courts, settings, isAdmin, isSaving, error, onSubmit, onClose }: MoveBookingDialogProps) {
  const currentTime = timeOf(booking.startLocal)
  const currentDuration = minutesBetween(currentTime, timeOf(booking.endLocal))
  const state = useBookingForm({
    courtId: booking.courtId,
    teamId: booking.teamId ?? '',
    date: dateOf(booking.startLocal),
    startTime: currentTime,
    durationMinutes: currentDuration,
    notes: booking.notes ?? '',
    createTeamEvent: false,
    area: booking.area,
  })
  const { date } = state.values
  const availability = useAvailability(date, isIsoDate(date))
  const [isTooLate] = useState(
    () => !isAdmin && booking.status === 'Confirmed' && (Date.parse(booking.startUtc) - Date.now()) / 3_600_000 < settings.cancellationHours,
  )

  const courtOptions = courts.some((c) => c.id === booking.courtId)
    ? courts
    : [{ id: booking.courtId, name: booking.courtName, allowsHalfBooking: booking.area !== 'Full' }, ...courts]

  const submit = (values: BookingForm) =>
    onSubmit({
      courtId: values.courtId,
      startLocal: toLocalDateTime(values.date, values.startTime),
      durationMinutes: values.durationMinutes,
      notes: booking.notes,
      area: courtOptions.find((c) => c.id === values.courtId)?.allowsHalfBooking ? values.area : 'Full',
    })

  const pickAlternative = (alternative: BookingAlternative) => {
    state.applyAlternative(alternative)
    if (!isSaving) void state.form.handleSubmit(submit)()
  }

  return (
    <Modal title={t('שינוי מועד')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void state.form.handleSubmit(submit)(e)} className="space-y-4">
        <p className="text-sm text-slate-600">
          {t('עכשיו:')} {courtWithArea(booking.courtName, booking.area)} · {formatDayHeading(dateOf(booking.startLocal))} ·{' '}
          <span className="whitespace-nowrap">{timeRangeOf(booking.startLocal, booking.endLocal)}</span>
        </p>
        {isTooLate ? (
          <Note>{t('נשארו פחות מ-{hours} שעות עד תחילת ההזמנה, ולכן רק מנהל האולם יכול להעביר אותה.', { hours: settings.cancellationHours })}</Note>
        ) : null}
        <BookingErrorAlert error={error} loginFrom="/bookings" onPickAlternative={pickAlternative} />
        <BookingSlotFields
          state={state}
          courts={courtOptions}
          startTimes={withCurrent(
            buildStartTimes(settings.openTime, settings.closeTime, settings.slotMinutes, settings.minBookingMinutes),
            currentTime,
          )}
          durations={withCurrent(buildDurations(settings.slotMinutes, settings.minBookingMinutes, MAX_BOOKING_MINUTES), currentDuration)}
          availability={availability.data && { date: availability.data.date, courts: withoutBooking(availability.data.courts, booking) }}
        />
        {booking.teamId ? (
          <Note>{t('האימון של הקבוצה יעבור יחד עם ההזמנה. אם שעת ההתחלה משתנה, השחקנים יתבקשו לענות שוב אם הם מגיעים.')}</Note>
        ) : null}
        {!isAdmin && settings.requiresApproval && booking.status === 'Confirmed' ? (
          <Note>{t('אחרי השינוי ההזמנה תחכה שוב לאישור של מנהל האולם.')}</Note>
        ) : null}
        <PriceNote />
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('חזרה')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('שמירת המועד החדש')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}

function Note({ children }: { children: string }) {
  return <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-950 ring-1 ring-amber-200">{children}</p>
}

import { useAuth } from '../../hooks/useAuth'
import { useTeams } from '../../hooks/useBookings'
import type { BookingFlow } from '../../hooks/useBookingFlow'
import { useCourts, useHallSettings } from '../../hooks/useCourts'
import type { Booking } from '../../models/booking'
import type { BookingDraft } from '../../utils/bookingDraft'
import { buildDurations, buildStartTimes } from '../../utils/hallTime'
import { isStaff } from '../../utils/roles'
import { MAX_BOOKING_MINUTES } from '../../utils/slotSelection'
import { BallLoader } from '../BallLoader'
import { BookingFormDialog } from '../BookingFormDialog'
import { Button } from '../Button'
import { Modal } from '../Modal'
import { SuccessNotice } from '../SuccessNotice'
import { t } from '../../i18n'

/** Sticky: the booking often started far down the page. */
export function BookingNotice({ flow }: { flow: BookingFlow }) {
  if (!flow.notice) return null
  return (
    <div className="sticky top-18 z-10">
      <SuccessNotice key={flow.notice} message={flow.notice} onClose={() => flow.setNotice(null)} />
    </div>
  )
}

interface BookingFlowDialogProps {
  flow: BookingFlow
  onCreated?: (booking: Booking) => void
}

/** The booking form, while the flow has something to book. */
export function BookingFlowDialog({ flow, onCreated }: BookingFlowDialogProps) {
  return flow.draft ? <FormForDraft flow={flow} draft={flow.draft} {...(onCreated ? { onCreated } : {})} /> : null
}

function FormForDraft({ flow, draft, onCreated }: BookingFlowDialogProps & { draft: BookingDraft }) {
  const { user } = useAuth()
  const canPickTeam = isStaff(user?.role)
  const courts = useCourts(false)
  const settings = useHallSettings()
  const teams = useTeams(canPickTeam)

  // The form fills itself once, when it opens, so it waits for everything it fills itself with.
  if (!courts.data || !settings.data || (canPickTeam && teams.isPending)) {
    const hasFailed = courts.isError || settings.isError
    return (
      <Modal title={t('הזמנת מגרש')} onClose={flow.close}>
        {hasFailed ? (
          <p role="alert" className="text-red-700">
            {t('לא הצלחנו לפתוח את טופס ההזמנה. נסו שוב בעוד רגע.')}
          </p>
        ) : (
          <BallLoader label={t('טוען…')} />
        )}
        <div className="flex justify-end">
          <Button variant="ghost" onClick={flow.close}>
            {t('סגירה')}
          </Button>
        </div>
      </Modal>
    )
  }

  const { openTime, closeTime, slotMinutes, minBookingMinutes } = settings.data
  return (
    <BookingFormDialog
      draft={draft}
      courts={courts.data}
      teams={canPickTeam ? (teams.data ?? []) : null}
      startTimes={buildStartTimes(openTime, closeTime, slotMinutes, minBookingMinutes)}
      durations={buildDurations(slotMinutes, minBookingMinutes, MAX_BOOKING_MINUTES)}
      isSaving={flow.isSaving}
      error={flow.error}
      onSubmit={(request) => flow.submit(request, onCreated)}
      onClose={flow.close}
    />
  )
}

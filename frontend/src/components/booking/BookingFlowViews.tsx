import { useState } from 'react'
import { useAuth } from '../../hooks/useAuth'
import { useTeams } from '../../hooks/useBookings'
import type { BookingFlow } from '../../hooks/useBookingFlow'
import { useCourts, useHallSettings } from '../../hooks/useCourts'
import type { Booking, TeamSummary } from '../../models/booking'
import type { Court, HallSettings } from '../../models/court'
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

/** Sticky: the booking often started far down the page. The live region is always mounted, so that its text is announced. */
export function BookingNotice({ flow }: { flow: BookingFlow }) {
  return (
    <div role="status" className={flow.notice ? 'sticky top-18 z-10' : 'sr-only'}>
      {flow.notice ? <SuccessNotice key={flow.notice} isInLiveRegion message={flow.notice} onClose={() => flow.setNotice(null)} /> : null}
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

  // The form fills itself once, when it opens, so it waits for everything it fills itself with, and then keeps it: a session
  // that ends while booking empties the cache, and the form must stay with what was typed.
  const [loaded, setLoaded] = useState<{ courts: Court[]; settings: HallSettings; teams: TeamSummary[] | null } | null>(null)
  if (!loaded && courts.data && settings.data && !(canPickTeam && teams.isPending)) {
    setLoaded({ courts: courts.data, settings: settings.data, teams: canPickTeam ? (teams.data ?? []) : null })
  }

  if (!loaded) {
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

  const { openTime, closeTime, slotMinutes, minBookingMinutes } = loaded.settings
  return (
    <BookingFormDialog
      draft={draft}
      courts={loaded.courts}
      teams={loaded.teams}
      startTimes={buildStartTimes(openTime, closeTime, slotMinutes, minBookingMinutes)}
      durations={buildDurations(slotMinutes, minBookingMinutes, MAX_BOOKING_MINUTES)}
      isSaving={flow.isSaving}
      error={flow.error}
      onSubmit={(request) => flow.submit(request, onCreated)}
      onClose={flow.close}
    />
  )
}

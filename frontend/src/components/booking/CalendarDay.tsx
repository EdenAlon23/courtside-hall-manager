import { useState } from 'react'
import type { useAvailability } from '../../hooks/useBookings'
import type { BookingFlow } from '../../hooks/useBookingFlow'
import type { SlotPicker } from '../../hooks/useSlotSelection'
import type { Booking, IsoDate } from '../../models/booking'
import { draftFromSelection } from '../../utils/bookingDraft'
import { timeOf } from '../../utils/hallTime'
import { motionSafeScrollBehavior } from '../../utils/motion'
import { BallLoader } from '../BallLoader'
import { CourtColumn } from '../CourtColumn'
import { CourtPicker } from '../CourtPicker'
import { CourtWindow } from './CourtWindow'
import { SelectionBar, SelectionHint } from './SelectionBar'
import { t } from '../../i18n'

interface CalendarDayProps {
  date: IsoDate
  availability: ReturnType<typeof useAvailability>
  /** The bookings of this day that the viewer may see. */
  bookings: Booking[]
  isPlayer: boolean
  selectedCourtId: string | null
  flow: BookingFlow
  picker: SlotPicker
  /** Shows a court on a day, which may be another one than `date`. */
  onShowCourt: (courtId: string, date: IsoDate) => void
}

/** The calendar's day view: the courts as pictures (each opens its window), then the hours to choose from. */
export function CalendarDay({ date, availability, bookings, isPlayer, selectedCourtId, flow, picker, onShowCourt }: CalendarDayProps) {
  const [windowCourtId, setWindowCourtId] = useState<string | null>(null)
  const courts = availability.data?.courts ?? []
  // Evenings are the busy hours, so each column opens at the first booking of the day or at 16:00, not at opening time.
  const firstBookingTime = bookings.map((b) => timeOf(b.startLocal)).sort()[0]
  const scrollToTime = firstBookingTime && firstBookingTime < '16:00' ? firstBookingTime : '16:00'
  const activeCourtId = selectedCourtId ?? courts[0]?.courtId ?? null
  const windowCourt = courts.find((c) => c.courtId === windowCourtId)

  return (
    <>
      {availability.isPending ? <BallLoader label={t('טוען זמינות…')} /> : null}
      {availability.isError ? (
        <p role="alert" className="text-red-700">
          {t('לא הצלחנו לטעון את היומן. ייתכן שהשרת מתעורר, נסו שוב בעוד רגע.')}
        </p>
      ) : null}

      {courts.length > 0 ? (
        <>
          <CourtPicker courts={courts} activeCourtId={activeCourtId} onOpen={setWindowCourtId} />
          <SelectionHint />
          <div className="grid gap-4 sm:grid-cols-[repeat(auto-fit,minmax(12rem,1fr))]">
            {courts.map((court) => (
              <CourtColumn
                key={court.courtId}
                court={court}
                bookings={bookings.filter((b) => b.courtId === court.courtId)}
                hiddenOnMobile={court.courtId !== activeCourtId}
                scrollToTime={scrollToTime}
                isPlayer={isPlayer}
                picker={picker}
              />
            ))}
          </div>
        </>
      ) : null}
      <SelectionBar picker={picker} placement="page" onBook={(selection) => flow.open(draftFromSelection(selection))} />

      {windowCourt ? (
        <CourtWindow
          court={{ id: windowCourt.courtId, name: windowCourt.courtName }}
          date={date}
          flow={flow}
          onShowInCalendar={(shownDate) => {
            onShowCourt(windowCourt.courtId, shownDate)
            // After the window closes, bring that court's column into view (on mobile it is the only one shown).
            requestAnimationFrame(() =>
              document.getElementById(`court-${windowCourt.courtId}`)?.scrollIntoView({ behavior: motionSafeScrollBehavior(), block: 'start' }),
            )
          }}
          onClose={() => setWindowCourtId(null)}
        />
      ) : null}
    </>
  )
}

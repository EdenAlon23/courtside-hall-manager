import { useMemo, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { AiBookingBox } from '../components/AiBookingBox'
import { BookingFormDialog, type BookingDraft } from '../components/BookingFormDialog'
import { CourtColumn } from '../components/CourtColumn'
import { CourtAvailabilityDialog, CourtPicker } from '../components/CourtPicker'
import { Button } from '../components/Button'
import { DayNavigator } from '../components/DayNavigator'
import { FormAlert } from '../components/FormAlert'
import { HolidayBadges } from '../components/HolidayBadges'
import { SelectField } from '../components/SelectField'
import { SeriesDialog } from '../components/SeriesDialog'
import { SuccessNotice } from '../components/SuccessNotice'
import { WeekAvailabilityTable } from '../components/WeekAvailabilityTable'
import { WeekNavigator } from '../components/WeekNavigator'
import { useAuth } from '../hooks/useAuth'
import {
  useAvailability,
  useBookingsInRange,
  useCreateBooking,
  useCreateSeries,
  useTeams,
  useWeekAvailability,
} from '../hooks/useBookings'
import { useCourts, useHallSettings } from '../hooks/useCourts'
import type { Booking, CourtArea, IsoDate } from '../models/booking'
import { STATUS_LABELS, courtWithArea } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { buildDurations, buildStartTimes, dateOf, isIsoDate, startOfWeek, timeOf, timeRangeOf, todayInHall, utcRangeAround } from '../utils/hallTime'
import { motionSafeScrollBehavior } from '../utils/motion'
import { countFreeHours } from '../utils/weekAvailability'
import { BallLoader } from '../components/BallLoader'
import { Icon } from '../components/Icon'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

type CalendarView = 'day' | 'week'

/**
 * Hall day view. Everyone sees free/taken slots (public availability, no personal data).
 * Coaches and admins also see the bookings they are allowed to see, labeled with the team, and can book a free slot in one tap.
 * Everyone else sees the free slots as plain text.
 * Court pictures on top open each court's availability in a popup. Mobile: one court column at a time (the picked picture).
 * Desktop: all courts side by side.
 */
export function CalendarPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const canBook = user?.role === 'Admin' || user?.role === 'Coach'
  const [searchParams, setSearchParams] = useSearchParams()
  // Day is the default view and is not itself written to the URL; the date and an explicit "week" view are (BR: reload/back must work).
  const view: CalendarView = searchParams.get('view') === 'week' ? 'week' : 'day'
  const dateParam = searchParams.get('date')
  // A mistyped or cut-off link opens today instead of breaking the page.
  const date: IsoDate = isIsoDate(dateParam) ? dateParam : todayInHall()
  const weekStart = startOfWeek(date)
  const courtParam = searchParams.get('court')
  /** The court whose availability popup is open (from the court pictures). */
  const [popupCourtId, setPopupCourtId] = useState<string | null>(null)
  const [draft, setDraft] = useState<BookingDraft | null>(null)
  const [isSeriesOpen, setSeriesOpen] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)

  const setDate = (next: IsoDate) =>
    setSearchParams((prev) => {
      const params = new URLSearchParams(prev)
      params.set('date', next)
      return params
    })
  const setView = (next: CalendarView) =>
    setSearchParams((prev) => {
      const params = new URLSearchParams(prev)
      if (next === 'week') {
        params.set('view', 'week')
        params.set('date', startOfWeek(date))
      } else {
        params.delete('view')
      }
      return params
    })
  /** From a week-view cell or day header: switch to the day view of that date, with the same court already selected. */
  const openDay = (openDate: IsoDate) =>
    setSearchParams((prev) => {
      const params = new URLSearchParams(prev)
      params.delete('view')
      params.set('date', openDate)
      return params
    })
  /** Kept in the URL (`court=<id>`) for both views, so a reload or the back button keeps the picked court (BR). */
  const setCourt = (id: string) =>
    setSearchParams((prev) => {
      const params = new URLSearchParams(prev)
      params.set('court', id)
      return params
    })

  const availability = useAvailability(date)
  const settings = useHallSettings()
  const courts = useCourts(false)
  const teams = useTeams(canBook)
  const range = utcRangeAround(date, 1)
  const visibleBookings = useBookingsInRange(range.fromUtc, range.toUtc, canBook)
  const createBooking = useCreateBooking()
  const createSeries = useCreateSeries()
  // An unknown/stale `court` id (e.g. a court since deactivated) is ignored rather than erroring: fall back to the default.
  const selectedCourt = courtParam && (courts.data ?? []).some((c) => c.id === courtParam) ? courtParam : null
  const weekCourtId = selectedCourt ?? courts.data?.[0]?.id ?? null
  const weekAvailability = useWeekAvailability(weekStart, view === 'week' ? weekCourtId : null)

  const bookingsOfDay = useMemo(
    () => (visibleBookings.data ?? []).filter((b) => dateOf(b.startLocal) === date && b.status !== 'Cancelled'),
    [visibleBookings.data, date],
  )

  const startTimes = settings.data
    ? buildStartTimes(settings.data.openTime, settings.data.closeTime, settings.data.slotMinutes, settings.data.minBookingMinutes)
    : []
  const durations = settings.data ? buildDurations(settings.data.slotMinutes, settings.data.minBookingMinutes) : []

  const openDraft = (courtId: string, startTime: string, area: CourtArea = 'Full') => {
    createBooking.reset()
    setDraft({ courtId, date, startTime, area })
  }

  const courtsToShow = availability.data?.courts ?? []
  // Evenings are the busy hours, so each column opens at the first booking of the day or at 16:00, not at opening time.
  const firstBookingTime = bookingsOfDay.map((b) => timeOf(b.startLocal)).sort()[0]
  const scrollToTime = firstBookingTime && firstBookingTime < '16:00' ? firstBookingTime : '16:00'
  const activeCourtId = selectedCourt ?? courtsToShow[0]?.courtId ?? null
  const popupCourt = courtsToShow.find((c) => c.courtId === popupCourtId) ?? null

  return (
    <div className="space-y-3 sm:space-y-5">
      <PageHeader
        title={t('יומן האולם')}
        actions={
          <Link
            to="/hall"
            className="inline-flex min-h-9 items-center gap-1.5 rounded-full px-3 text-sm font-semibold text-brand-700 ring-1 ring-brand-200 hover:bg-brand-50"
          >
            <Icon name="hall" className="size-4" />
            {t('מפת האולם עכשיו')}
          </Link>
        }
      />

      {notice ? <SuccessNotice key={notice} message={notice} onClose={() => setNotice(null)} /> : null}

      <div className="flex flex-wrap items-center justify-between gap-2">
        {/* Plain buttons, not the `tab`/`tabpanel` ARIA pattern: there is no roving-tabindex arrow-key navigation here,
            and (unlike UtilizationReportPage's range buttons, the same pattern) each press swaps the whole view below. */}
        <div role="group" aria-label={t('תצוגת היומן')} className="flex w-fit gap-1 rounded-xl bg-slate-100 p-1">
          <button
            type="button"
            aria-pressed={view === 'day'}
            onClick={() => setView('day')}
            className="min-h-9 rounded-lg px-3 sm:px-4 text-sm font-semibold text-slate-600 transition focus-visible:ring-2 focus-visible:ring-brand-500 aria-pressed:bg-white aria-pressed:text-brand-700 aria-pressed:shadow-sm"
          >
            {t('יום')}
          </button>
          <button
            type="button"
            aria-pressed={view === 'week'}
            onClick={() => setView('week')}
            className="min-h-9 rounded-lg px-3 sm:px-4 text-sm font-semibold text-slate-600 transition focus-visible:ring-2 focus-visible:ring-brand-500 aria-pressed:bg-white aria-pressed:text-brand-700 aria-pressed:shadow-sm"
          >
            {t('שבוע')}
          </button>
        </div>
        {view === 'day' && canBook ? (
          <div className="flex gap-1.5">
            <Button
              variant="secondary"
              size="sm"
              onClick={() => {
                createSeries.reset()
                setSeriesOpen(true)
              }}
            >
              {t('הזמנה קבועה')}
            </Button>
            <Button
              size="sm"
              onClick={() => openDraft(activeCourtId ?? '', startTimes.find((time) => time >= '18:00') ?? startTimes[0] ?? '')}
            >
              {t('הזמנה חדשה')}
            </Button>
          </div>
        ) : null}
      </div>

      {view === 'day' && canBook ? (
        <AiBookingBox
          onUseProposal={(proposed) => {
            createBooking.reset()
            // One update for both: two `setSearchParams` calls in a row do not queue, the second would drop the date.
            setSearchParams((prev) => {
              const params = new URLSearchParams(prev)
              params.set('date', proposed.date)
              params.set('court', proposed.courtId)
              return params
            })
            setDraft(proposed)
          }}
        />
      ) : null}

      {view === 'day' ? (
        <>
          <DayNavigator date={date} onChange={setDate} />
          <HolidayBadges date={date} />
        </>
      ) : (
        <>
          <WeekNavigator start={weekStart} onChange={setDate} />
          <div className="max-w-xs">
            <SelectField
              label={t('מגרש')}
              value={weekCourtId ?? ''}
              options={(courts.data ?? []).map((c) => ({ value: c.id, label: c.name }))}
              onChange={(e) => setCourt(e.target.value)}
            />
          </div>
        </>
      )}

      {!user ? (
        <p className="text-sm text-slate-600">
          {t('משבצות פנויות מוצגות לכולם. כדי להזמין,')}{' '}
          <button type="button" className="font-semibold text-brand-700 underline" onClick={() => void navigate('/login')}>
            {t('התחברו כמאמן')}
          </button>
          .
        </p>
      ) : null}

      {view === 'week' ? (
        <>
          <FormAlert error={weekAvailability.error} />
          {weekAvailability.isPending ? <BallLoader label={t('טוען זמינות…')} /> : null}
          {/* Announces the result once per change of court or week (the text only changes when the data does, same
              technique as UtilizationReportPage's range/court announcement). */}
          <p role="status" className="sr-only">
            {weekAvailability.isSuccess
              ? t('הזמינות של {court} עודכנה: {hours} שעות פנויות השבוע.', {
                  court: weekAvailability.data.courtName,
                  hours: countFreeHours(weekAvailability.data),
                })
              : ''}
          </p>
          {weekAvailability.data ? <WeekAvailabilityTable week={weekAvailability.data} onOpenDay={openDay} /> : null}
        </>
      ) : null}

      {view === 'day' ? (
        <>
          {availability.isPending ? <BallLoader label={t('טוען זמינות…')} /> : null}
          {availability.isError ? (
            <p role="alert" className="text-red-700">
              {t('לא הצלחנו לטעון את היומן. ייתכן שהשרת מתעורר, נסו שוב בעוד רגע.')}
            </p>
          ) : null}

          {courtsToShow.length > 0 ? (
            <>
              <CourtPicker courts={courtsToShow} activeCourtId={activeCourtId} onOpen={setPopupCourtId} />

              <div className="grid gap-4 sm:grid-cols-[repeat(auto-fit,minmax(12rem,1fr))]">
                {courtsToShow.map((court) => (
                  <CourtColumn
                    key={court.courtId}
                    court={court}
                    bookings={bookingsOfDay.filter((b) => b.courtId === court.courtId)}
                    hiddenOnMobile={court.courtId !== activeCourtId}
                    scrollToTime={scrollToTime}
                    onPick={canBook ? (startTime, area) => openDraft(court.courtId, startTime, area) : undefined}
                  />
                ))}
              </div>
            </>
          ) : null}

          {popupCourt ? (
            <CourtAvailabilityDialog
              court={popupCourt}
              date={date}
              canBook={canBook}
              isSignedIn={user !== null}
              onBook={(startTime, area) => {
                setPopupCourtId(null)
                setCourt(popupCourt.courtId)
                openDraft(popupCourt.courtId, startTime, area)
              }}
              onShowInCalendar={() => {
                setPopupCourtId(null)
                setCourt(popupCourt.courtId)
                // After the dialog closes, bring that court's column into view (on mobile it is the only one shown).
                requestAnimationFrame(() =>
                  document
                    .getElementById(`court-${popupCourt.courtId}`)
                    ?.scrollIntoView({ behavior: motionSafeScrollBehavior(), block: 'start' }),
                )
              }}
              onClose={() => setPopupCourtId(null)}
            />
          ) : null}
        </>
      ) : null}

      {draft && courts.data && settings.data ? (
        <BookingFormDialog
          draft={draft}
          courts={courts.data}
          teams={teams.data ?? []}
          startTimes={startTimes}
          durations={durations}
          availability={availability.data}
          isSaving={createBooking.isPending}
          error={createBooking.error}
          onSubmit={(request) =>
            createBooking.mutate(request, {
              onSuccess: (booking) => {
                setDraft(null)
                setNotice(describeCreated(booking))
              },
            })
          }
          onClose={() => setDraft(null)}
        />
      ) : null}

      {isSeriesOpen && courts.data && settings.data ? (
        <SeriesDialog
          courts={courts.data}
          teams={teams.data ?? []}
          defaultDate={date}
          startTimes={startTimes}
          durations={durations}
          preview={createSeries.data?.dryRun ? createSeries.data : null}
          isSaving={createSeries.isPending}
          error={createSeries.error}
          onPreview={(request) => createSeries.mutate({ request, dryRun: true })}
          onConfirm={(request) =>
            createSeries.mutate(
              { request, dryRun: false },
              {
                onSuccess: (result) => {
                  setSeriesOpen(false)
                  setNotice(t('נוצרו {count} הזמנות קבועות.', { count: result.created.length }))
                },
              },
            )
          }
          onClose={() => setSeriesOpen(false)}
        />
      ) : null}
    </div>
  )
}

function describeCreated(booking: Booking): string {
  const when = timeRangeOf(booking.startLocal, booking.endLocal)
  const status = booking.status === 'Pending' ? ` (${STATUS_LABELS.Pending})` : ''
  return t('ההזמנה נקלטה{status}: {court}, {when}, {price}.', {
    status,
    court: courtWithArea(booking.courtName, booking.area),
    when,
    price: formatShekels(booking.price),
  })
}

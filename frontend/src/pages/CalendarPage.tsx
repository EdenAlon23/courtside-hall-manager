import { useMemo, useState } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router'
import { AiBookingBox } from '../components/AiBookingBox'
import { BookCourtLink } from '../components/booking/BookCourtLink'
import { BookingFlowDialog, BookingNotice } from '../components/booking/BookingFlowViews'
import { CalendarDay } from '../components/booking/CalendarDay'
import { Button } from '../components/Button'
import { DayNavigator } from '../components/DayNavigator'
import { FormAlert } from '../components/FormAlert'
import { HolidayBadges } from '../components/HolidayBadges'
import { SelectField } from '../components/SelectField'
import { SeriesDialog } from '../components/SeriesDialog'
import { WeekAvailabilityTable } from '../components/WeekAvailabilityTable'
import { WeekNavigator } from '../components/WeekNavigator'
import { useAuth } from '../hooks/useAuth'
import { useBookingFlow } from '../hooks/useBookingFlow'
import { useBookingLink } from '../hooks/useBookingLink'
import { useAvailability, useBookingsInRange, useCreateSeries, useTeams, useWeekAvailability } from '../hooks/useBookings'
import { useCourts, useHallSettings } from '../hooks/useCourts'
import { useSlotSelection } from '../hooks/useSlotSelection'
import type { IsoDate } from '../models/booking'
import { newBookingPath } from '../utils/bookingDraft'
import { buildDurations, buildStartTimes, dateOf, isIsoDate, startOfWeek, todayInHall, utcRangeAround } from '../utils/hallTime'
import { isStaff } from '../utils/roles'
import { countFreeHours } from '../utils/weekAvailability'
import { BallLoader } from '../components/BallLoader'
import { Icon } from '../components/Icon'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

type CalendarView = 'day' | 'week'

/**
 * The hall calendar, by day or by week. Everyone sees free/taken slots (public availability, no personal data) and can choose hours;
 * a visitor signs in before booking. People also see the bookings they are allowed to see: a player's own, a coach's and their teams',
 * everything for an admin. Coaches and admins also get series and the AI box.
 */
export function CalendarPage() {
  const { user } = useAuth()
  const location = useLocation()
  const canBookForTeam = isStaff(user?.role)
  const [searchParams, setSearchParams] = useSearchParams()
  // Day is the default view and is not itself written to the URL; the date and an explicit "week" view are (BR: reload/back must work).
  const view: CalendarView = searchParams.get('view') === 'week' ? 'week' : 'day'
  const dateParam = searchParams.get('date')
  // A mistyped or cut-off link opens today instead of breaking the page.
  const date: IsoDate = isIsoDate(dateParam) ? dateParam : todayInHall()
  const weekStart = startOfWeek(date)
  const courtParam = searchParams.get('court')
  const [isSeriesOpen, setSeriesOpen] = useState(false)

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
  /** One update for both: two `setSearchParams` calls in a row do not queue, the second would drop the date. */
  const showCourt = (courtId: string, shownDate: IsoDate, options?: { replace: boolean }) =>
    setSearchParams((prev) => {
      const params = new URLSearchParams(prev)
      params.set('date', shownDate)
      params.set('court', courtId)
      return params
    }, options)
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
  const teams = useTeams(canBookForTeam)
  const range = utcRangeAround(date, 1)
  const visibleBookings = useBookingsInRange(range.fromUtc, range.toUtc, user !== null)
  const createSeries = useCreateSeries()
  // An unknown/stale `court` id (e.g. a court since deactivated) is ignored rather than erroring: fall back to the default.
  const selectedCourt = courtParam && (courts.data ?? []).some((c) => c.id === courtParam) ? courtParam : null

  const flow = useBookingFlow()
  const picker = useSlotSelection(date, availability.data, flow.isSaving)
  useBookingLink(flow, { date, courtId: selectedCourt, isReady: !courts.isPending })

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

      <BookingNotice flow={flow} />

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
        <div className="flex flex-wrap gap-1.5">
          {canBookForTeam ? (
            <Button
              variant="secondary"
              onClick={() => {
                createSeries.reset()
                setSeriesOpen(true)
              }}
            >
              {t('הזמנה קבועה')}
            </Button>
          ) : null}
          {user ? (
            <Button isLoading={flow.isFinding} onClick={() => void flow.openFirstFree(date, selectedCourt)}>
              <Icon name="plus" />
              {t('הזמנת מגרש')}
            </Button>
          ) : (
            <BookCourtLink to={newBookingPath(date, selectedCourt)} />
          )}
        </div>
      </div>

      {view === 'day' && canBookForTeam ? (
        <AiBookingBox
          onUseProposal={(proposed) => {
            showCourt(proposed.courtId, proposed.date)
            flow.open(proposed)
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
          <Link to="/login" state={{ from: location.pathname + location.search }} className="font-semibold text-brand-700 underline">
            {t('התחברו')}
          </Link>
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
        <CalendarDay
          date={date}
          availability={availability}
          bookings={bookingsOfDay}
          isPlayer={user?.role === 'Player'}
          selectedCourtId={selectedCourt}
          flow={flow}
          picker={picker}
          onShowCourt={showCourt}
        />
      ) : null}

      <BookingFlowDialog
        flow={flow}
        onCreated={(booking) => {
          picker.clear()
          // The form may have been on another day or court: show the new booking in its place.
          showCourt(booking.courtId, dateOf(booking.startLocal), { replace: true })
        }}
      />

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
                  flow.setNotice(t('נוצרו {count} הזמנות קבועות.', { count: result.created.length }))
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

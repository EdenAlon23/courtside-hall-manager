import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { AiBookingBox } from '../components/AiBookingBox'
import { BookingFormDialog, type BookingDraft } from '../components/BookingFormDialog'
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
import type { Booking, CourtArea, CourtAvailability, IsoDate } from '../models/booking'
import { STATUS_LABELS, courtWithArea } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { buildDurations, buildStartTimes, dateOf, isIsoDate, startOfWeek, timeOf, timeRangeOf, todayInHall, utcRangeAround } from '../utils/hallTime'
import { motionSafeScrollBehavior } from '../utils/motion'
import { countFreeHours } from '../utils/weekAvailability'
import { BallLoader } from '../components/BallLoader'
import { getLang, t } from '../i18n'

type CalendarView = 'day' | 'week'

/**
 * Hall day view. Everyone sees free/taken slots (public availability, no personal data).
 * Coaches and admins also see the bookings they are allowed to see, labeled with the team, and can book a free slot in one tap.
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
    if (!canBook) {
      void navigate('/login')
      return
    }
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
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-3">
          <h1 className="text-2xl font-black sm:text-3xl">{t('יומן האולם')}</h1>
          <Link to="/hall" className="rounded-full px-3 py-1 text-sm font-semibold text-brand-700 ring-1 ring-brand-200 hover:bg-brand-50">
            {t('🏟️ מפת האולם עכשיו')}
          </Link>
        </div>
        {view === 'day' && canBook ? (
          <div className="flex gap-2">
            <Button
              variant="secondary"
              onClick={() => {
                createSeries.reset()
                setSeriesOpen(true)
              }}
            >
              {t('הזמנה קבועה')}
            </Button>
            <Button onClick={() => openDraft(activeCourtId ?? '', startTimes.find((t) => t >= '18:00') ?? startTimes[0] ?? '')}>
              {t('הזמנה חדשה')}
            </Button>
          </div>
        ) : null}
      </div>

      {notice ? <SuccessNotice key={notice} message={notice} onClose={() => setNotice(null)} /> : null}

      {/* Plain buttons, not the `tab`/`tabpanel` ARIA pattern: there is no roving-tabindex arrow-key navigation here,
          and (unlike UtilizationReportPage's range buttons, the same pattern) each press swaps the whole view below. */}
      <div role="group" aria-label={t('תצוגת היומן')} className="flex w-fit gap-1 rounded-xl bg-slate-100 p-1">
        <button
          type="button"
          aria-pressed={view === 'day'}
          onClick={() => setView('day')}
          className="min-h-9 rounded-lg px-4 text-sm font-semibold text-slate-600 transition focus-visible:ring-2 focus-visible:ring-brand-500 aria-pressed:bg-white aria-pressed:text-brand-700 aria-pressed:shadow-sm"
        >
          {t('יום')}
        </button>
        <button
          type="button"
          aria-pressed={view === 'week'}
          onClick={() => setView('week')}
          className="min-h-9 rounded-lg px-4 text-sm font-semibold text-slate-600 transition focus-visible:ring-2 focus-visible:ring-brand-500 aria-pressed:bg-white aria-pressed:text-brand-700 aria-pressed:shadow-sm"
        >
          {t('שבוע')}
        </button>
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
                    canBook={canBook}
                    scrollToTime={scrollToTime}
                    onPick={(startTime, area) => openDraft(court.courtId, startTime, area)}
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

/** Half A is the right half of the court, so its cell goes on the right: first in RTL, second in LTR. */
const HALF_ORDER: Record<CourtArea, string> =
  getLang() === 'he' ? { Full: 'order-1', HalfA: 'order-1', HalfB: 'order-2' } : { Full: 'order-1', HalfA: 'order-2', HalfB: 'order-1' }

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

interface CourtColumnProps {
  court: CourtAvailability
  bookings: Booking[]
  hiddenOnMobile: boolean
  canBook: boolean
  scrollToTime: string
  onPick: (startTime: string, area?: CourtArea) => void
}

function CourtColumn({ court, bookings, hiddenOnMobile, canBook, scrollToTime, onPick }: CourtColumnProps) {
  const listRef = useRef<HTMLUListElement>(null)

  useEffect(() => {
    const list = listRef.current
    const row = list?.querySelector<HTMLElement>(`[data-time="${scrollToTime}"]`)
    if (list && row) list.scrollTop = row.offsetTop // the list is `relative`, so offsetTop is measured from it
  }, [scrollToTime, court.slots, hiddenOnMobile])

  return (
    <section
      id={`court-${court.courtId}`}
      aria-label={court.courtName}
      className={`card rounded-2xl p-3 shadow-sm ring-1 ring-slate-200 ${hiddenOnMobile ? 'hidden sm:block' : ''}`}
    >
      <h3 className="mb-2 hidden font-bold sm:block">{court.courtName}</h3>
      <ul ref={listRef} className="relative max-h-[60vh] space-y-1 overflow-y-auto pe-1">
        {court.slots.map((slot) => {
          const time = timeOf(slot.startLocal)
          const here = bookings.filter((b) => b.startLocal <= slot.startLocal && b.endLocal > slot.startLocal)
          const freeHalf: CourtArea | null = slot.isAvailable ? null : slot.halfAAvailable ? 'HalfA' : slot.halfBAvailable ? 'HalfB' : null
          if (here.length > 0 || (!slot.isAvailable && freeHalf)) {
            // Halves taken by bookings this user can't see (another coach's) still show as taken, without a name.
            const takenHalves = slot.isAvailable ? 0 : freeHalf ? 1 : 2
            const visibleHalves = here.some((b) => b.area === 'Full') ? 2 : here.length
            const hiddenHalves = Math.max(0, takenHalves - visibleHalves)
            const hiddenArea: CourtArea = here.some((b) => b.area === 'HalfA') || freeHalf === 'HalfA' ? 'HalfB' : 'HalfA'
            // A half-court slot shows what is on each half: the booking(s) we may see, and a button for the free half.
            return (
              <li key={time} data-time={time} className="flex min-h-9 items-stretch gap-1 text-sm">
                <span className="flex w-11 shrink-0 items-center tabular-nums text-slate-500">{time}</span>
                {here.map((booking) => (
                  <span
                    key={booking.id}
                    className={`flex min-w-0 flex-1 items-center rounded-lg px-2 text-snow shadow-[inset_0_1px_0_rgb(255_255_255/0.15)] ${HALF_ORDER[booking.area]}`}
                    style={{ backgroundColor: booking.teamColor ?? '#475569' }}
                    title={courtWithArea(booking.teamName ?? t('הזמנה פרטית'), booking.area)}
                  >
                    {booking.startLocal === slot.startLocal ? (
                      <span className="truncate font-semibold">
                        {booking.area !== 'Full' ? '½ ' : ''}
                        {booking.teamName ?? booking.notes ?? t('הזמנה פרטית')}
                        {booking.status === 'Pending' ? t(' · ממתין') : ''}
                      </span>
                    ) : null}
                  </span>
                ))}
                {hiddenHalves > 0 ? (
                  <span className={`flex flex-1 items-center rounded-lg bg-slate-100 px-2 text-slate-500 ${HALF_ORDER[hiddenArea]}`}>
                    {t('½ תפוס')}
                  </span>
                ) : null}
                {freeHalf ? (
                  <button
                    type="button"
                    onClick={() => onPick(time, freeHalf)}
                    className={`${HALF_ORDER[freeHalf]} flex flex-1 items-center rounded-lg px-2 text-start ring-1 ring-emerald-200/70 transition hover:bg-emerald-50 hover:ring-emerald-700/60 focus-visible:ring-2 focus-visible:ring-brand-500`}
                  >
                    <span className="truncate text-emerald-700">{canBook ? t('½ פנוי · להזמנה') : t('½ פנוי')}</span>
                  </button>
                ) : null}
              </li>
            )
          }
          if (!slot.isAvailable) {
            return (
              <li
                key={time}
                data-time={time}
                className="flex min-h-9 items-center gap-2 rounded-lg bg-slate-100 px-2 text-sm text-slate-500"
              >
                <span className="w-11 tabular-nums">{time}</span>
                <span>{t('לא זמין')}</span>
              </li>
            )
          }
          return (
            <li key={time} data-time={time}>
              <button
                type="button"
                onClick={() => onPick(time)}
                className="flex min-h-9 w-full items-center gap-2 rounded-lg px-2 text-start text-sm ring-1 ring-emerald-200/70 transition hover:-translate-y-px hover:bg-emerald-50 hover:ring-emerald-700/60 focus-visible:ring-2 focus-visible:ring-brand-500"
              >
                <span className="w-11 tabular-nums">{time}</span>
                <span className="text-emerald-700">{canBook ? t('פנוי · להזמנה') : t('פנוי')}</span>
              </button>
            </li>
          )
        })}
      </ul>
    </section>
  )
}

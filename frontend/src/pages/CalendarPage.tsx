import { useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { AiBookingBox } from '../components/AiBookingBox'
import { BookingFormDialog, type BookingDraft } from '../components/BookingFormDialog'
import { Button } from '../components/Button'
import { DayNavigator } from '../components/DayNavigator'
import { SeriesDialog } from '../components/SeriesDialog'
import { SuccessNotice } from '../components/SuccessNotice'
import { useAuth } from '../hooks/useAuth'
import { useAvailability, useBookingsInRange, useCreateBooking, useCreateSeries, useTeams } from '../hooks/useBookings'
import { useCourts, useHallSettings } from '../hooks/useCourts'
import type { Booking, CourtAvailability, IsoDate } from '../models/booking'
import { STATUS_LABELS } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { buildDurations, buildStartTimes, dateOf, timeOf, todayInHall, utcRangeAround } from '../utils/hallTime'
import { BallLoader } from '../components/BallLoader'

/**
 * Hall day view. Everyone sees free/taken slots (public availability, no personal data).
 * Coaches and admins also see the bookings they are allowed to see, labeled with the team, and can book a free slot in one tap.
 * Mobile: one court at a time (tabs). Desktop: all courts side by side.
 */
export function CalendarPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const canBook = user?.role === 'Admin' || user?.role === 'Coach'
  const [date, setDate] = useState<IsoDate>(todayInHall())
  const [selectedCourt, setSelectedCourt] = useState<string | null>(null)
  const [draft, setDraft] = useState<BookingDraft | null>(null)
  const [isSeriesOpen, setSeriesOpen] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)

  const availability = useAvailability(date)
  const settings = useHallSettings()
  const courts = useCourts(false)
  const teams = useTeams(canBook)
  const range = utcRangeAround(date, 1)
  const visibleBookings = useBookingsInRange(range.fromUtc, range.toUtc, canBook)
  const createBooking = useCreateBooking()
  const createSeries = useCreateSeries()

  const bookingsOfDay = useMemo(
    () => (visibleBookings.data ?? []).filter((b) => dateOf(b.startLocal) === date && b.status !== 'Cancelled'),
    [visibleBookings.data, date],
  )

  const startTimes = settings.data
    ? buildStartTimes(settings.data.openTime, settings.data.closeTime, settings.data.slotMinutes, settings.data.minBookingMinutes)
    : []
  const durations = settings.data ? buildDurations(settings.data.slotMinutes, settings.data.minBookingMinutes) : []

  const openDraft = (courtId: string, startTime: string) => {
    if (!canBook) {
      void navigate('/login')
      return
    }
    createBooking.reset()
    setDraft({ courtId, date, startTime })
  }

  const courtsToShow = availability.data?.courts ?? []
  // Evenings are the busy hours, so each column opens at the first booking of the day or at 16:00, not at opening time.
  const firstBookingTime = bookingsOfDay.map((b) => timeOf(b.startLocal)).sort()[0]
  const scrollToTime = firstBookingTime && firstBookingTime < '16:00' ? firstBookingTime : '16:00'
  const activeCourtId = selectedCourt ?? courtsToShow[0]?.courtId ?? null

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-black sm:text-3xl">יומן האולם</h1>
        {canBook ? (
          <div className="flex gap-2">
            <Button
              variant="secondary"
              onClick={() => {
                createSeries.reset()
                setSeriesOpen(true)
              }}
            >
              הזמנה קבועה
            </Button>
            <Button onClick={() => openDraft(activeCourtId ?? '', startTimes.find((t) => t >= '18:00') ?? startTimes[0] ?? '')}>
              הזמנה חדשה
            </Button>
          </div>
        ) : null}
      </div>

      {notice ? <SuccessNotice key={notice} message={notice} onClose={() => setNotice(null)} /> : null}

      {canBook ? (
        <AiBookingBox
          onUseProposal={(proposed) => {
            createBooking.reset()
            setDate(proposed.date)
            setSelectedCourt(proposed.courtId)
            setDraft(proposed)
          }}
        />
      ) : null}

      <DayNavigator date={date} onChange={setDate} />

      {!user ? (
        <p className="text-sm text-slate-600">
          משבצות פנויות מוצגות לכולם. כדי להזמין,{' '}
          <button type="button" className="font-semibold text-brand-700 underline" onClick={() => void navigate('/login')}>
            התחברו כמאמן
          </button>
          .
        </p>
      ) : null}

      {availability.isPending ? <BallLoader label="טוען זמינות…" /> : null}
      {availability.isError ? (
        <p role="alert" className="text-red-700">
          לא הצלחנו לטעון את היומן. ייתכן שהשרת מתעורר, נסו שוב בעוד רגע.
        </p>
      ) : null}

      {courtsToShow.length > 0 ? (
        <>
          <div role="tablist" aria-label="מגרשים" className="flex gap-2 overflow-x-auto sm:hidden">
            {courtsToShow.map((court) => (
              <button
                key={court.courtId}
                type="button"
                role="tab"
                aria-selected={court.courtId === activeCourtId}
                onClick={() => setSelectedCourt(court.courtId)}
                className={`min-h-11 shrink-0 rounded-full px-4 text-sm font-semibold ${court.courtId === activeCourtId ? 'bg-brand-600 text-snow shadow-glow' : 'bg-white ring-1 ring-slate-300'}`}
              >
                {court.courtName}
              </button>
            ))}
          </div>

          <div className="grid gap-4 sm:grid-cols-[repeat(auto-fit,minmax(12rem,1fr))]">
            {courtsToShow.map((court) => (
              <CourtColumn
                key={court.courtId}
                court={court}
                bookings={bookingsOfDay.filter((b) => b.courtId === court.courtId)}
                hiddenOnMobile={court.courtId !== activeCourtId}
                canBook={canBook}
                scrollToTime={scrollToTime}
                onPick={(startTime) => openDraft(court.courtId, startTime)}
              />
            ))}
          </div>
        </>
      ) : null}

      {draft && courts.data && settings.data ? (
        <BookingFormDialog
          draft={draft}
          courts={courts.data}
          teams={teams.data ?? []}
          startTimes={startTimes}
          durations={durations}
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
                  setNotice(`נוצרו ${result.created.length} הזמנות קבועות.`)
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
  // LRI/PDI keep "19:00–20:30" in reading order inside the Hebrew sentence.
  const when = `\u2066${timeOf(booking.startLocal)}–${timeOf(booking.endLocal)}\u2069`
  const status = booking.status === 'Pending' ? ` (${STATUS_LABELS.Pending})` : ''
  return `ההזמנה נקלטה${status}: ${booking.courtName}, ${when}, ${formatShekels(booking.price)}.`
}

interface CourtColumnProps {
  court: CourtAvailability
  bookings: Booking[]
  hiddenOnMobile: boolean
  canBook: boolean
  scrollToTime: string
  onPick: (startTime: string) => void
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
      aria-label={court.courtName}
      className={`card rounded-2xl p-3 shadow-sm ring-1 ring-slate-200 ${hiddenOnMobile ? 'hidden sm:block' : ''}`}
    >
      <h3 className="mb-2 hidden font-bold sm:block">{court.courtName}</h3>
      <ul ref={listRef} className="relative max-h-[60vh] space-y-1 overflow-y-auto pe-1">
        {court.slots.map((slot) => {
          const time = timeOf(slot.startLocal)
          const booking = bookings.find((b) => b.startLocal <= slot.startLocal && b.endLocal > slot.startLocal)
          if (booking) {
            const isFirst = booking.startLocal === slot.startLocal
            return (
              <li
                key={time}
                data-time={time}
                className="flex min-h-9 items-center gap-2 rounded-lg px-2 text-sm text-snow shadow-[inset_0_1px_0_rgb(255_255_255/0.15)]"
                style={{ backgroundColor: booking.teamColor ?? '#475569' }}
              >
                <span className="w-11 tabular-nums opacity-80">{time}</span>
                {isFirst ? (
                  <span className="truncate font-semibold">
                    {booking.teamName ?? booking.notes ?? 'הזמנה פרטית'}
                    {booking.status === 'Pending' ? ' · ממתין' : ''}
                  </span>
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
                <span>לא זמין</span>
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
                <span className="text-emerald-700">{canBook ? 'פנוי · להזמנה' : 'פנוי'}</span>
              </button>
            </li>
          )
        })}
      </ul>
    </section>
  )
}

import { useEffect, useRef, useState } from 'react'
import { BallIcon, BallLoader } from '../components/BallLoader'
import { BookingFlowDialog, BookingNotice } from '../components/booking/BookingFlowViews'
import { CourtWindow } from '../components/booking/CourtWindow'
import { Icon } from '../components/Icon'
import { CourtDiagram } from '../components/CourtDiagram'
import { useAuth } from '../hooks/useAuth'
import { useBookingFlow } from '../hooks/useBookingFlow'
import { useAvailability, useBookingsInRange } from '../hooks/useBookings'
import type { CourtAvailability } from '../models/booking'
import { COURT_AREA_LABELS, bookingName } from '../utils/bookingLabels'
import { nowTimeInHall, occupancyAt, type CourtOccupancy, type HalfOccupant } from '../utils/hallLive'
import { formatDayHeading, timeOf, todayInHall, utcRangeAround } from '../utils/hallTime'
import { PageHeader } from '../components/PageHeader'
import { dirOf, getLang, t } from '../i18n'

const LIVE_TICK_MS = 30_000
const TAKEN_FILL = 'rgba(148, 163, 184, 0.35)'

/**
 * "The hall right now": every court drawn from above, with the team on each half (or the whole court).
 * Live mode follows the clock; the slider shows any other time today. Visitors see free/taken only,
 * players their own bookings, coaches their own teams, the hall admin everyone (the same rules as the calendar).
 * Pressing a court opens its free hours.
 */
export function HallPage() {
  const { user } = useAuth()
  const isPlayer = user?.role === 'Player'
  const flow = useBookingFlow()
  const timeRef = useRef<HTMLInputElement>(null)
  const [openCourt, setOpenCourt] = useState<CourtAvailability | null>(null)
  const [now, setNow] = useState(() => new Date())
  const [pickedTime, setPickedTime] = useState<string | null>(null)

  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), LIVE_TICK_MS)
    return () => window.clearInterval(id)
  }, [])

  const date = todayInHall(now)
  const time = pickedTime ?? nowTimeInHall(now)
  const availability = useAvailability(date)
  const range = utcRangeAround(date, 1)
  const bookings = useBookingsInRange(range.fromUtc, range.toUtc, Boolean(user))
  const courts = availability.data?.courts ?? []
  const slotTimes = courts[0]?.slots.map((s) => timeOf(s.startLocal)) ?? []
  const occupancies = courts.map((court) => ({ court, occupancy: occupancyAt(court, bookings.data ?? [], date, time) }))
  const inUse = occupancies.filter(({ occupancy }) => occupancy.halfA.kind !== 'free' || occupancy.halfB.kind !== 'free').length

  return (
    <div className="space-y-5">
      <PageHeader
        title={pickedTime ? t('האולם ב-{time}', { time: pickedTime }) : t('האולם עכשיו')}
        subtitle={
          <>
            {formatDayHeading(date)} · {courts.length > 0 ? t('{inUse} מתוך {total} מגרשים בשימוש', { inUse, total: courts.length }) : ''}
          </>
        }
        actions={
          pickedTime ? (
            <button
              type="button"
              onClick={() => {
                // This button is about to disappear.
                timeRef.current?.focus()
                setPickedTime(null)
              }}
              className="rounded-full bg-brand-600 px-4 py-2 text-sm font-semibold text-snow"
            >
              {t('חזרה לזמן אמת')}
            </button>
          ) : (
            <span className="inline-flex items-center gap-2 rounded-full bg-emerald-50 px-3 py-1.5 text-sm font-semibold text-emerald-700 ring-1 ring-emerald-200">
              <span className="size-2 animate-pulse-brief rounded-full bg-emerald-500" aria-hidden="true" />
              {t('בזמן אמת ·')} <span dir="ltr">{time}</span>
            </span>
          )
        }
      />

      <BookingNotice flow={flow} />

      {slotTimes.length > 0 ? (
        <label className="block space-y-1">
          <span className="text-sm font-medium">{t('שעה ביום')}</span>
          <input
            ref={timeRef}
            type="range"
            min={0}
            max={slotTimes.length - 1}
            value={Math.max(0, nearestIndex(slotTimes, time))}
            aria-valuetext={time}
            onChange={(e) => setPickedTime(slotTimes[Number(e.target.value)] ?? null)}
            className="w-full accent-brand-600"
          />
          {/* Follows the page direction, like the range input: the first slot sits at the start side in both languages. */}
          <span className="flex justify-between text-xs text-slate-500">
            <span>{slotTimes[0]}</span>
            <span>{slotTimes[slotTimes.length - 1]}</span>
          </span>
        </label>
      ) : null}

      {availability.isPending ? <BallLoader label={t('טוען את האולם…')} /> : null}
      {availability.isError ? (
        <p role="alert" className="text-red-700">
          {t('לא הצלחנו לטעון את האולם. ייתכן שהשרת מתעורר, נסו שוב בעוד רגע.')}
        </p>
      ) : null}

      <ul className="grid gap-4 sm:grid-cols-2">
        {occupancies.map(({ court, occupancy }) => (
          <li key={court.courtId}>
            <CourtLiveCard court={court} occupancy={occupancy} isPlayer={isPlayer} onOpen={() => setOpenCourt(court)} />
          </li>
        ))}
      </ul>

      <p className="flex flex-wrap gap-4 text-xs text-slate-500">
        <Legend swatch="bg-transparent ring-1 ring-orange-300/70" label={t('פנוי')} />
        <Legend swatch="bg-slate-400/40" label={t('תפוס')} />
        <Legend swatch="bg-brand-500" label={isPlayer ? t('ההזמנה שלי') : user ? t('בצבע הקבוצה') : t('התחברו כדי לראות את ההזמנות שלכם')} />
      </p>

      {openCourt ? (
        <CourtWindow
          court={{ id: openCourt.courtId, name: openCourt.courtName }}
          date={date}
          flow={flow}
          onClose={() => setOpenCourt(null)}
        />
      ) : null}
      <BookingFlowDialog flow={flow} />
    </div>
  )
}

interface CourtLiveCardProps {
  court: CourtAvailability
  occupancy: CourtOccupancy
  isPlayer: boolean
  onOpen: () => void
}

function CourtLiveCard({ court, occupancy, isPlayer, onOpen }: CourtLiveCardProps) {
  const fill = (half: HalfOccupant) =>
    half.kind === 'booking' ? withAlpha(half.booking.teamColor ?? (isPlayer ? '#F97316' : '#64748B'), 0.55) : half.kind === 'taken' ? TAKEN_FILL : 'transparent'
  const summary = describe(court, occupancy, isPlayer)

  return (
    <section aria-label={`${court.courtName}: ${summary}`} className="card relative space-y-2 rounded-2xl p-3 ring-1 ring-slate-200 transition hover:ring-brand-500/60">
      <h2 className="flex items-center justify-between font-bold">
        {/* The button covers the whole card. */}
        <button
          type="button"
          aria-haspopup="dialog"
          onClick={onOpen}
          className="text-start outline-none after:absolute after:inset-0 after:z-1 after:rounded-2xl focus-visible:after:ring-2 focus-visible:after:ring-brand-500"
        >
          {court.courtName}
          <span className="sr-only">: {t('שעות פנויות והזמנה')}</span>
        </button>
        {occupancy.isClosed ? <span className="text-xs font-normal text-slate-500">{t('סגור בשעה הזו')}</span> : null}
      </h2>
      <CourtDiagram
        halfAFill={occupancy.isClosed ? TAKEN_FILL : fill(occupancy.halfA)}
        halfBFill={occupancy.isClosed ? TAKEN_FILL : fill(occupancy.halfB)}
        className="overflow-hidden rounded-xl"
      >
        {occupancy.isClosed ? null : occupancy.isFullCourt ? (
          <div className="absolute inset-0 flex items-center justify-center p-2">
            <Occupant half={occupancy.halfA} isPlayer={isPlayer} />
          </div>
        ) : (
          // dir=ltr + row-reverse: half A (right) is drawn on the right in every locale.
          <div className="absolute inset-0 flex flex-row-reverse" dir="ltr">
            {[occupancy.halfA, occupancy.halfB].map((half, i) => (
              <div key={i} className="flex flex-1 items-center justify-center p-2" dir={dirOf(getLang())}>
                <Occupant half={half} isPlayer={isPlayer} />
              </div>
            ))}
          </div>
        )}
      </CourtDiagram>
      <p className="sr-only">{summary}</p>
      <p aria-hidden="true" className="flex items-center gap-1 text-sm font-semibold text-brand-700">
        {t('שעות פנויות והזמנה')}
        <Icon name="chevronEnd" className="size-4 rtl:rotate-180" />
      </p>
    </section>
  )
}

function Occupant({ half, isPlayer }: { half: HalfOccupant; isPlayer: boolean }) {
  if (half.kind === 'free')
    return <span className="rounded-full bg-night/75 px-2 py-0.5 text-xs font-semibold text-emerald-300">{t('פנוי')}</span>
  if (half.kind === 'taken')
    return <span className="rounded-full bg-night/75 px-2 py-0.5 text-xs font-semibold text-snow">{t('תפוס')}</span>
  const { booking } = half
  return (
    <span className="flex max-w-full animate-pop flex-col items-center gap-1 text-center">
      <BallIcon className="size-10 drop-shadow-[0_4px_6px_rgb(0_0_0/0.55)] sm:size-12" />
      <span className="max-w-full truncate rounded-full bg-night/70 px-2 py-0.5 text-xs font-bold text-snow">
        {bookingName(booking, isPlayer)}
      </span>
      <span className="rounded-full bg-night/60 px-2 text-[0.65rem] text-snow/80" dir="ltr">
        {t('עד {time}', { time: timeOf(booking.endLocal) })}
      </span>
    </span>
  )
}

function Legend({ swatch, label }: { swatch: string; label: string }) {
  return (
    <span className="inline-flex items-center gap-1.5">
      <span aria-hidden="true" className={`size-3 rounded-sm ${swatch}`} />
      {label}
    </span>
  )
}

/** One sentence per court for screen readers, since the drawing itself is decorative. */
function describe(court: CourtAvailability, o: CourtOccupancy, isPlayer: boolean): string {
  if (o.isClosed) return t('סגור')
  const name = (h: HalfOccupant) =>
    h.kind === 'booking' ? bookingName(h.booking, isPlayer) : h.kind === 'taken' ? t('תפוס') : t('פנוי')
  if (o.isFullCourt) return court.allowsHalfBooking ? t('מגרש מלא: {name}', { name: name(o.halfA) }) : name(o.halfA)
  return `${COURT_AREA_LABELS.HalfA}: ${name(o.halfA)}. ${COURT_AREA_LABELS.HalfB}: ${name(o.halfB)}.`
}

function nearestIndex(times: string[], time: string): number {
  const index = times.findLastIndex((t) => t <= time)
  return index === -1 ? 0 : index
}

function withAlpha(hex: string, alpha: number): string {
  const n = Number.parseInt(hex.slice(1), 16)
  return `rgba(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}, ${alpha})`
}

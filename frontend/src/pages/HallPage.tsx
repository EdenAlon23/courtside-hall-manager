import { useEffect, useMemo, useState } from 'react'
import { BallLoader } from '../components/BallLoader'
import { CourtDiagram } from '../components/CourtDiagram'
import { TeamAvatar } from '../components/TeamAvatar'
import { useAuth } from '../hooks/useAuth'
import { useAvailability, useBookingsInRange, useTeams } from '../hooks/useBookings'
import type { CourtAvailability, TeamSummary } from '../models/booking'
import { COURT_AREA_LABELS } from '../utils/bookingLabels'
import { nowTimeInHall, occupancyAt, type CourtOccupancy, type HalfOccupant } from '../utils/hallLive'
import { formatDayHeading, timeOf, todayInHall, utcRangeAround } from '../utils/hallTime'
import { dirOf, getLang, t } from '../i18n'

const LIVE_TICK_MS = 30_000
const TAKEN_FILL = 'rgba(148, 163, 184, 0.35)'

/**
 * "The hall right now": every court drawn from above, with the team on each half (or the whole court).
 * Live mode follows the clock; the slider shows any other time today. Visitors see free/taken only,
 * coaches see their own teams, the hall admin sees everyone (the same rules as the calendar).
 */
export function HallPage() {
  const { user } = useAuth()
  const canSeeTeams = user?.role === 'Admin' || user?.role === 'Coach'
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
  const teams = useTeams(canSeeTeams)

  const teamsById = useMemo(() => new Map((teams.data ?? []).map((t) => [t.id, t])), [teams.data])
  const courts = availability.data?.courts ?? []
  const slotTimes = courts[0]?.slots.map((s) => timeOf(s.startLocal)) ?? []
  const occupancies = courts.map((court) => ({ court, occupancy: occupancyAt(court, bookings.data ?? [], date, time) }))
  const inUse = occupancies.filter(({ occupancy }) => occupancy.halfA.kind !== 'free' || occupancy.halfB.kind !== 'free').length

  return (
    <div className="space-y-5">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-black sm:text-3xl">{pickedTime ? t('האולם ב-{time}', { time: pickedTime }) : t('האולם עכשיו')}</h1>
          <p className="text-sm text-slate-600">
            {formatDayHeading(date)} · {courts.length > 0 ? t('{inUse} מתוך {total} מגרשים בשימוש', { inUse, total: courts.length }) : ''}
          </p>
        </div>
        {pickedTime ? (
          <button
            type="button"
            onClick={() => setPickedTime(null)}
            className="rounded-full bg-brand-600 px-4 py-2 text-sm font-semibold text-snow"
          >
            {t('חזרה לזמן אמת')}
          </button>
        ) : (
          <span className="inline-flex items-center gap-2 rounded-full bg-emerald-50 px-3 py-1.5 text-sm font-semibold text-emerald-700 ring-1 ring-emerald-200">
            <span className="size-2 animate-pulse rounded-full bg-emerald-500 motion-reduce:animate-none" aria-hidden="true" />
            {t('בזמן אמת ·')} <span dir="ltr">{time}</span>
          </span>
        )}
      </header>

      {slotTimes.length > 0 ? (
        <label className="block space-y-1">
          <span className="text-sm font-medium">{t('שעה ביום')}</span>
          <input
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
            <CourtLiveCard court={court} occupancy={occupancy} teamsById={teamsById} />
          </li>
        ))}
      </ul>

      <p className="flex flex-wrap gap-4 text-xs text-slate-500">
        <Legend swatch="bg-transparent ring-1 ring-orange-300/70" label={t('פנוי')} />
        <Legend swatch="bg-slate-400/40" label={t('תפוס')} />
        <Legend swatch="bg-brand-500" label={canSeeTeams ? t('בצבע הקבוצה') : t('התחברו כמאמן כדי לראות את הקבוצות שלכם')} />
      </p>
    </div>
  )
}

function CourtLiveCard({
  court,
  occupancy,
  teamsById,
}: {
  court: CourtAvailability
  occupancy: CourtOccupancy
  teamsById: Map<string, TeamSummary>
}) {
  const fill = (half: HalfOccupant) =>
    half.kind === 'booking' ? withAlpha(half.booking.teamColor ?? '#64748B', 0.55) : half.kind === 'taken' ? TAKEN_FILL : 'transparent'
  const summary = describe(court, occupancy)

  return (
    <section aria-label={`${court.courtName}: ${summary}`} className="card space-y-2 rounded-2xl p-3 ring-1 ring-slate-200">
      <h2 className="flex items-center justify-between font-bold">
        {court.courtName}
        {occupancy.isClosed ? <span className="text-xs font-normal text-slate-500">{t('סגור בשעה הזו')}</span> : null}
      </h2>
      <CourtDiagram
        halfAFill={occupancy.isClosed ? TAKEN_FILL : fill(occupancy.halfA)}
        halfBFill={occupancy.isClosed ? TAKEN_FILL : fill(occupancy.halfB)}
        className="overflow-hidden rounded-xl"
      >
        {occupancy.isClosed ? null : occupancy.isFullCourt ? (
          <div className="absolute inset-0 flex items-center justify-center p-2">
            <Occupant half={occupancy.halfA} teamsById={teamsById} />
          </div>
        ) : (
          // dir=ltr + row-reverse: half A (right) is drawn on the right in every locale.
          <div className="absolute inset-0 flex flex-row-reverse" dir="ltr">
            {[occupancy.halfA, occupancy.halfB].map((half, i) => (
              <div key={i} className="flex flex-1 items-center justify-center p-2" dir={dirOf(getLang())}>
                <Occupant half={half} teamsById={teamsById} />
              </div>
            ))}
          </div>
        )}
      </CourtDiagram>
      <p className="sr-only">{summary}</p>
    </section>
  )
}

function Occupant({ half, teamsById }: { half: HalfOccupant; teamsById: Map<string, TeamSummary> }) {
  if (half.kind === 'free') return <span className="rounded-full bg-night/75 px-2 py-0.5 text-xs font-semibold text-emerald-300">{t('פנוי')}</span>
  if (half.kind === 'taken') return <span className="rounded-full bg-night/75 px-2 py-0.5 text-xs font-semibold text-snow">{t('תפוס')}</span>
  const { booking } = half
  const team = booking.teamId ? teamsById.get(booking.teamId) : undefined
  return (
    <span className="flex max-w-full animate-pop flex-col items-center gap-1 text-center">
      {booking.teamId ? (
        <TeamAvatar
          team={{
            id: booking.teamId,
            name: booking.teamName ?? '',
            color: booking.teamColor ?? '#64748B',
            imageUpdatedAt: team?.imageUpdatedAt ?? null,
          }}
          className="size-10 sm:size-12"
        />
      ) : null}
      <span className="max-w-full truncate rounded-full bg-night/70 px-2 py-0.5 text-xs font-bold text-snow">
        {booking.teamName ?? booking.notes ?? t('הזמנה פרטית')}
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
function describe(court: CourtAvailability, o: CourtOccupancy): string {
  if (o.isClosed) return t('סגור')
  const name = (h: HalfOccupant) => (h.kind === 'booking' ? (h.booking.teamName ?? t('הזמנה פרטית')) : h.kind === 'taken' ? t('תפוס') : t('פנוי'))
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

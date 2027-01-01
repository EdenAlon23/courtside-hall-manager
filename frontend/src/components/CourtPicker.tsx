import { useMemo } from 'react'
import type { CourtAvailability } from '../models/booking'
import { summarizeCourtDay, type CourtDaySummary } from '../utils/courtSummary'
import { BallIcon } from './BallLoader'
import { CourtDiagram } from './CourtDiagram'
import { t } from '../i18n'

const OPEN_FILL = 'rgba(34, 197, 94, 0.16)'
const TAKEN_FILL = 'rgba(15, 23, 42, 0.55)'

/** Green when most of the day is open, amber when it is filling up, grey when nothing is left. */
function tone(summary: CourtDaySummary): { label: string; text: string; bar: string; glow: string } {
  if (summary.ranges.length === 0) return { label: t('מלא'), text: 'text-slate-500', bar: 'bg-slate-500', glow: '' }
  if (summary.openShare < 0.35)
    return { label: t('כמעט מלא'), text: 'text-amber-600', bar: 'bg-amber-500', glow: 'shadow-[0_0_24px_-6px_rgb(245_158_11/0.6)]' }
  return { label: t('פנוי'), text: 'text-emerald-700', bar: 'bg-emerald-500', glow: 'shadow-[0_0_28px_-6px_rgb(34_197_94/0.55)]' }
}

interface CourtPickerProps {
  courts: CourtAvailability[]
  activeCourtId: string | null
  onOpen: (courtId: string) => void
}

/**
 * The hall's courts as pictures. Each card draws its court, shows how open the day is and, while there is room left,
 * a ball dribbling across it. Tapping a card opens that court's availability and lets you book it (see CourtWindow).
 */
export function CourtPicker({ courts, activeCourtId, onOpen }: CourtPickerProps) {
  return (
    <div
      role="list"
      aria-label={t('מגרשים')}
      className="-mx-4 flex snap-x gap-3 overflow-x-auto px-4 py-1 sm:mx-0 sm:grid sm:grid-cols-[repeat(auto-fit,minmax(13rem,1fr))] sm:overflow-visible sm:px-0"
    >
      {courts.map((court, index) => (
        <CourtCard
          key={court.courtId}
          court={court}
          index={index}
          isActive={court.courtId === activeCourtId}
          onOpen={() => onOpen(court.courtId)}
        />
      ))}
    </div>
  )
}

function CourtCard({ court, index, isActive, onOpen }: { court: CourtAvailability; index: number; isActive: boolean; onOpen: () => void }) {
  const summary = useMemo(() => summarizeCourtDay(court), [court])
  const look = tone(summary)
  const isOpen = summary.ranges.length > 0
  const freeCount = summary.fullFree + summary.halfFree

  return (
    <div role="listitem" className="w-[9.5rem] shrink-0 snap-start sm:w-auto">
      <button
        type="button"
        onClick={onOpen}
        aria-haspopup="dialog"
        aria-label={t('{court}: {status}, {count} משבצות פנויות. לחצו לזמינות', {
          court: court.courtName,
          status: look.label,
          count: freeCount,
        })}
        className={`card group block w-full rounded-2xl p-2 text-start sm:p-2.5 ring-1 transition duration-200 hover:-translate-y-1 hover:ring-brand-500/60 ${look.glow} ${isActive ? 'ring-2 ring-brand-500' : 'ring-slate-200'}`}
        style={{ animationDelay: `${index * 90}ms` }}
      >
        <CourtDiagram
          drawLines
          halfAFill={isOpen ? OPEN_FILL : TAKEN_FILL}
          halfBFill={isOpen ? OPEN_FILL : TAKEN_FILL}
          className="overflow-hidden rounded-xl ring-1 ring-slate-200/60"
        >
          {/* A light sweep across the floor on hover, like an arena spotlight. */}
          <span aria-hidden="true" className="court-sweep pointer-events-none absolute inset-0" />
          {isOpen ? (
            <span aria-hidden="true" className="court-dribble pointer-events-none absolute inset-x-[12%] bottom-[22%] h-6">
              <span className="court-dribble-x absolute bottom-0 block size-5">
                <BallIcon className="court-dribble-y block size-5 drop-shadow-[0_3px_4px_rgb(0_0_0/0.6)]" />
              </span>
            </span>
          ) : (
            <span className="absolute inset-0 flex items-center justify-center">
              <span className="rounded-full bg-night/80 px-3 py-1 text-xs font-bold text-snow/90">{t('אין משבצות פנויות')}</span>
            </span>
          )}
        </CourtDiagram>

        <div className="mt-1.5 flex items-center justify-between gap-2 sm:mt-2.5">
          <span className="truncate font-bold">{court.courtName}</span>
          <span className={`flex shrink-0 items-center gap-1.5 text-xs font-semibold ${look.text}`}>
            <span className={`size-2 rounded-full ${look.bar} ${isOpen ? 'animate-pulse-brief' : ''}`} aria-hidden="true" />
            {look.label}
          </span>
        </div>
        <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-slate-200" aria-hidden="true">
          <div className={`court-meter h-full rounded-full ${look.bar}`} style={{ width: `${Math.round(summary.openShare * 100)}%` }} />
        </div>
        <p className="mt-1.5 hidden text-xs text-slate-500 sm:block">
          {isOpen ? t('{count} משבצות פנויות · לחצו לפרטים', { count: freeCount }) : t('לחצו לפרטים')}
        </p>
      </button>
    </div>
  )
}

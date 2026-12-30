import { useMemo } from 'react'
import { Link } from 'react-router'
import type { CourtArea, CourtAvailability, IsoDate } from '../models/booking'
import { courtAreaLabel } from '../utils/bookingLabels'
import { summarizeCourtDay, type CourtDaySummary } from '../utils/courtSummary'
import { formatDayHeading, timeRange } from '../utils/hallTime'
import { BallIcon } from './BallLoader'
import { Button } from './Button'
import { CourtDiagram } from './CourtDiagram'
import { Modal } from './Modal'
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
 * a ball dribbling across it. Tapping a card opens that court's availability (see CourtAvailabilityDialog).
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
            <span className={`size-2 rounded-full ${look.bar} ${isOpen ? 'animate-pulse' : ''}`} aria-hidden="true" />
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

interface CourtAvailabilityDialogProps {
  court: CourtAvailability
  date: IsoDate
  canBook: boolean
  /** A signed-in player cannot book, so "log in to book" would lead nowhere. */
  isSignedIn: boolean
  onBook: (startTime: string, area: CourtArea) => void
  onShowInCalendar: () => void
  onClose: () => void
}

/** One court's day in a popup: the free windows, every bookable start time, and a way to book it. */
export function CourtAvailabilityDialog({ court, date, canBook, isSignedIn, onBook, onShowInCalendar, onClose }: CourtAvailabilityDialogProps) {
  const summary = useMemo(() => summarizeCourtDay(court), [court])
  const look = tone(summary)
  const first = summary.starts[0]
  const halfOnly = summary.halfFree > 0

  return (
    <Modal title={court.courtName} onClose={onClose}>
      <p className="-mt-2 text-sm text-slate-500">{formatDayHeading(date)}</p>

      <CourtDiagram
        drawLines
        halfAFill={summary.ranges.length > 0 ? OPEN_FILL : TAKEN_FILL}
        halfBFill={summary.ranges.length > 0 ? OPEN_FILL : TAKEN_FILL}
        className="overflow-hidden rounded-xl ring-1 ring-slate-200"
      >
        <span className="absolute inset-0 flex items-center justify-center">
          <span className={`rounded-full bg-night/80 px-3 py-1 text-sm font-bold ${look.text}`}>
            {summary.ranges.length > 0
              ? t('{count} משבצות פנויות', { count: summary.fullFree + summary.halfFree })
              : t('אין משבצות פנויות')}
          </span>
        </span>
      </CourtDiagram>

      {summary.ranges.length > 0 ? (
        <>
          <section className="space-y-2">
            <h3 className="text-sm font-semibold">{t('חלונות פנויים')}</h3>
            <ul className="flex flex-wrap gap-2">
              {summary.ranges.map((range) => (
                <li
                  key={`${range.start}-${range.area}`}
                  className="rounded-full bg-emerald-50 px-3 py-1 text-sm text-emerald-700 ring-1 ring-emerald-200"
                >
                  {timeRange(range.start, range.end)}
                  {range.area !== 'Full' ? ` · ${courtAreaLabel(range.area)}` : ''}
                </li>
              ))}
            </ul>
          </section>

          <section className="space-y-2">
            <h3 className="text-sm font-semibold">{canBook ? t('בחרו שעת התחלה להזמנה') : t('שעות התחלה פנויות')}</h3>
            <div className="grid grid-cols-4 gap-1.5 sm:grid-cols-6">
              {summary.starts.map((start) =>
                canBook ? (
                  <button
                    key={start.time}
                    type="button"
                    onClick={() => onBook(start.time, start.area)}
                    className="min-h-10 rounded-lg text-sm tabular-nums ring-1 ring-emerald-200/70 transition hover:-translate-y-px hover:bg-emerald-50 hover:ring-emerald-700/60"
                  >
                    {start.area !== 'Full' ? '½ ' : ''}
                    {start.time}
                  </button>
                ) : (
                  <span
                    key={start.time}
                    className="flex min-h-10 items-center justify-center rounded-lg text-sm tabular-nums ring-1 ring-slate-200"
                  >
                    {start.area !== 'Full' ? '½ ' : ''}
                    {start.time}
                  </span>
                ),
              )}
            </div>
            {halfOnly ? <p className="text-xs text-slate-500">{t('½ = רק חצי מהמגרש פנוי בשעה הזו.')}</p> : null}
          </section>
        </>
      ) : (
        <p className="text-sm text-slate-600">{t('המגרש תפוס לכל היום. נסו מגרש אחר או יום אחר.')}</p>
      )}

      <div className="flex flex-wrap justify-end gap-2 pt-1">
        <Button variant="ghost" onClick={onClose}>
          {t('סגירה')}
        </Button>
        <Button variant="secondary" onClick={onShowInCalendar}>
          {t('הצגה ביומן')}
        </Button>
        {canBook ? (
          first ? (
            <Button onClick={() => onBook(first.time, first.area)}>{t('להזמנת המגרש')}</Button>
          ) : null
        ) : isSignedIn ? null : (
          <Link
            to="/login"
            className="inline-flex min-h-11 items-center rounded-xl bg-brand-600 px-4 font-semibold text-snow shadow-glow hover:bg-brand-800"
          >
            {t('התחברו כדי להזמין')}
          </Link>
        )}
      </div>
    </Modal>
  )
}

import type { RsvpStatus, TeamEvent } from '../models/team'
import { dateOf, formatDayHeading, timeOf, timeRangeOf } from '../utils/hallTime'
import { EVENT_TYPE_LABELS, RSVP_LABELS, RSVP_STYLES } from '../utils/teamLabels'
import { Button } from './Button'
import { ShareActions } from './ExternalLinks'
import { t } from '../i18n'

interface EventCardProps {
  event: TeamEvent
  /** Captured once by the page (render must stay pure), used to hide actions on events that already started. */
  now: number
  /** Manager view shows counts and actions; player view shows RSVP buttons. */
  canManage: boolean
  showTeam?: boolean
  /** False shows the manager's counts without the remind, edit and cancel buttons. */
  showManageActions?: boolean
  onRsvp?: (event: TeamEvent, status: RsvpStatus) => void
  onShowRsvps?: (event: TeamEvent) => void
  onRemind?: (event: TeamEvent) => void
  onEdit?: (event: TeamEvent) => void
  onCancel?: (event: TeamEvent) => void
}

const RSVP_CHOICES: RsvpStatus[] = ['Going', 'Maybe', 'NotGoing']

export function EventCard({
  event,
  now,
  canManage,
  showTeam = false,
  showManageActions = true,
  onRsvp,
  onShowRsvps,
  onRemind,
  onEdit,
  onCancel,
}: EventCardProps) {
  const noAnswer = event.rosterCount - event.goingCount - event.notGoingCount - event.maybeCount
  const isPast = Date.parse(event.startUtc) <= now
  const isOpen = !event.isCancelled && !isPast
  const canChange = isOpen && canManage && showManageActions

  return (
    <li className={`space-y-2 card rounded-2xl p-3 shadow-sm ring-1 ring-slate-200 ${event.isCancelled ? 'opacity-60' : ''}`}>
      <div className="flex items-start gap-3">
        <span aria-hidden="true" className="mt-1 h-10 w-1.5 shrink-0 rounded-full" style={{ backgroundColor: event.teamColor }} />
        <div className="min-w-0 flex-1 space-y-0.5">
          <p className="text-xs font-semibold text-slate-500">
            {EVENT_TYPE_LABELS[event.type]}
            {showTeam ? ` · ${event.teamName}` : ''}
          </p>
          <p className={`font-bold ${event.isCancelled ? 'line-through' : ''}`}>{event.title}</p>
          <p className="text-sm text-slate-600">
            {formatDayHeading(dateOf(event.startLocal))} ·{' '}
            <span className="tabular-nums">{timeRangeOf(event.startLocal, event.endLocal)}</span>
            {event.location ? ` · ${event.location}` : ''}
          </p>
          {event.isCancelled ? <p className="text-sm font-semibold text-red-700">{t('האירוע בוטל')}</p> : null}
        </div>
      </div>

      {canManage ? (
        <button
          type="button"
          onClick={() => onShowRsvps?.(event)}
          className="flex min-h-8 flex-wrap items-center gap-1.5 rounded-xl hover:bg-slate-50"
        >
          <span className="sr-only">{t('מי מגיע: ')}</span>
          <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${RSVP_STYLES.Going}`}>{t('{count} מגיעים', { count: event.goingCount })}</span>
          {event.maybeCount > 0 ? (
            <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${RSVP_STYLES.Maybe}`}>{t('{count} אולי', { count: event.maybeCount })}</span>
          ) : null}
          {event.notGoingCount > 0 ? (
            <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${RSVP_STYLES.NotGoing}`}>{t('{count} לא', { count: event.notGoingCount })}</span>
          ) : null}
          <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${RSVP_STYLES.None}`}>{t('{count} לא ענו', { count: noAnswer })}</span>
        </button>
      ) : isOpen ? (
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">{t('מגיע/ה?')}</legend>
          <div className="grid grid-cols-3 gap-2">
            {RSVP_CHOICES.map((status) => (
              <button
                key={status}
                type="button"
                aria-pressed={event.myRsvp === status}
                onClick={() => onRsvp?.(event, status)}
                className={`min-h-11 rounded-xl text-sm font-semibold ring-1 ring-slate-300 transition aria-pressed:ring-2 aria-pressed:ring-ink ${
                  event.myRsvp === status ? RSVP_STYLES[status] : 'bg-white hover:bg-slate-50'
                }`}
              >
                {RSVP_LABELS[status]}
              </button>
            ))}
          </div>
        </fieldset>
      ) : event.myRsvp ? (
        <p className="text-sm">
          {t('ענית:')}{' '}
          <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${RSVP_STYLES[event.myRsvp]}`}>{RSVP_LABELS[event.myRsvp]}</span>
        </p>
      ) : null}

      {isOpen ? (
        <div className="flex flex-wrap items-center gap-1.5">
          {canChange ? (
            <>
              {noAnswer > 0 ? (
                <Button variant="secondary" size="sm" aria-label={t('תזכורת למי שלא ענה')} onClick={() => onRemind?.(event)}>
                  {t('תזכורת')}
                </Button>
              ) : null}
              <Button variant="secondary" size="sm" onClick={() => onEdit?.(event)}>
                {t('עריכה')}
              </Button>
              <Button variant="quietDanger" size="sm" onClick={() => onCancel?.(event)}>
                {t('ביטול אירוע')}
              </Button>
            </>
          ) : null}
          <ShareActions
            compact={canChange}
            entry={{ id: event.id, title: `${event.title} · ${event.teamName}`, startUtc: event.startUtc, endUtc: event.endUtc }}
            place={event.location}
            heading={
              event.title === EVENT_TYPE_LABELS[event.type]
                ? `${event.title} · ${event.teamName}`
                : `${EVENT_TYPE_LABELS[event.type]} · ${event.teamName}: ${event.title}`
            }
            when={`${formatDayHeading(dateOf(event.startLocal))} · ${timeOf(event.startLocal)}–${timeOf(event.endLocal)}`}
          />
        </div>
      ) : null}
    </li>
  )
}

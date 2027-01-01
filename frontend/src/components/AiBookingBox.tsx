import { useState, type FormEvent } from 'react'
import type { BookingProposal } from '../models/ai'
import type { CourtArea } from '../models/booking'
import { describeAiError } from '../services/aiService'
import { useAiQuota, useParseBooking } from '../hooks/useAi'
import type { BookingDraft } from '../utils/bookingDraft'
import { STATUS_LABELS, courtWithArea } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { dateOf, formatDayHeading, formatDuration, minutesBetween, timeOf, timeRangeOf } from '../utils/hallTime'
import { Button } from './Button'
import { Icon } from './Icon'
import { t } from '../i18n'

interface AiBookingBoxProps {
  /** Opens the regular booking form, prefilled. The form's own submit is the only path that creates a booking (BR-08). */
  onUseProposal: (draft: BookingDraft) => void
}

const EXAMPLE = t('מגרש 2 ביום שלישי ב-20:00 לשעתיים להפועל נוער')

/**
 * Free-text booking: the coach writes a sentence, the server turns it into a checked proposal (price, availability,
 * opening hours), and the coach continues to the normal form to confirm. Any failure leaves the normal form one tap away.
 */
export function AiBookingBox({ onUseProposal }: AiBookingBoxProps) {
  const [text, setText] = useState('')
  // Phones only: closed it is one line above the calendar. The fields stay mounted, so the text and the proposal are kept.
  const [isExpanded, setExpanded] = useState(false)
  const parse = useParseBooking()
  const quota = useAiQuota(true)
  const proposal = parse.data

  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (text.trim().length >= 3) parse.mutate(text.trim())
  }

  const quotaLeft = quota.data ? quota.data.limit - quota.data.used : null

  return (
    <section aria-labelledby="ai-booking-title" className="card rounded-2xl p-2 ps-3 shadow-sm ring-1 ring-slate-200 sm:p-4">
      <div className="flex items-center justify-between gap-2">
        <h2 id="ai-booking-title" className="flex items-center gap-2 text-sm font-bold sm:text-base">
          <span aria-hidden="true" className="rounded-md bg-brand-600 px-1.5 py-0.5 text-xs font-black text-snow">
            AI
          </span>
          {t('הזמנה בשפה חופשית')}
        </h2>
        <Button
          variant="ghost"
          size="sm"
          className="sm:hidden"
          aria-expanded={isExpanded}
          aria-controls="ai-booking-body"
          aria-label={isExpanded ? t('צמצום: הזמנה בשפה חופשית') : t('הרחבה: הזמנה בשפה חופשית')}
          onClick={() => setExpanded(!isExpanded)}
        >
          {isExpanded ? t('צמצום') : t('הרחבה')}
          <Icon name="chevronDown" className={`size-4 transition-transform ${isExpanded ? 'rotate-180' : ''}`} />
        </Button>
      </div>
      <div id="ai-booking-body" className={`space-y-3 pt-3 ${isExpanded ? '' : 'hidden sm:block'}`}>
        {quota.data ? (
          <p className="text-xs text-slate-500">
            {quota.data.isLiveModel ? 'Claude' : t('מצב דמו: מנתח כללים')} · {t('נותרו {count} בקשות היום', { count: quotaLeft ?? 0 })}
          </p>
        ) : null}
        <form onSubmit={submit} className="flex flex-col gap-2 sm:flex-row">
          <label htmlFor="ai-booking-text" className="sr-only">
            {t('תארו את ההזמנה במילים')}
          </label>
          <input
            id="ai-booking-text"
            value={text}
            maxLength={500}
            onChange={(e) => setText(e.target.value)}
            placeholder={t('למשל: {example}', { example: EXAMPLE })}
            className="block min-h-11 w-full rounded-xl border border-slate-400 bg-white px-3 py-2.5 text-base shadow-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100"
          />
          <Button type="submit" isLoading={parse.isPending} disabled={text.trim().length < 3 || quotaLeft === 0} className="shrink-0">
            {t('הצע הזמנה')}
          </Button>
        </form>

        {parse.isError ? (
          <p role="alert" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
            {describeAiError(parse.error)}
          </p>
        ) : null}
        {proposal ? <ProposalView proposal={proposal} onUse={onUseProposal} /> : null}
      </div>
    </section>
  )
}

function ProposalView({ proposal, onUse }: { proposal: BookingProposal; onUse: (draft: BookingDraft) => void }) {
  const { preview } = proposal

  if (!proposal.isComplete && !preview) {
    return (
      <div role="status" className="space-y-1 rounded-xl bg-amber-50 p-4 text-sm text-amber-950 ring-1 ring-amber-200">
        {proposal.clarificationQuestion ? <p className="font-semibold">{proposal.clarificationQuestion}</p> : null}
        {proposal.issues.map((issue) => (
          <p key={issue}>{issue}</p>
        ))}
        <p className="text-xs">{t('אפשר לדייק את המשפט ולנסות שוב.')}</p>
      </div>
    )
  }
  if (!preview) return null

  const toDraft = (courtId: string, startLocal: string, endLocal: string, area: CourtArea): BookingDraft => ({
    courtId,
    area,
    date: dateOf(startLocal),
    startTime: timeOf(startLocal),
    durationMinutes: minutesBetween(timeOf(startLocal), timeOf(endLocal)),
    teamId: preview.teamId,
  })

  return (
    <div role="status" className="animate-rise space-y-3 rounded-xl bg-slate-50 p-4 ring-1 ring-slate-200">
      <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm sm:grid-cols-4">
        <Item label={t('מגרש')} value={courtWithArea(preview.courtName, preview.area)} />
        <Item label={t('קבוצה')} value={preview.teamName ?? t('פרטית')} />
        <Item label={t('מתי')} value={`${formatDayHeading(dateOf(preview.startLocal))}, ${timeRangeOf(preview.startLocal, preview.endLocal)}`} />
        <Item label={t('מחיר')} value={`${formatShekels(preview.price)} · ${formatDuration(preview.durationMinutes)}`} />
      </dl>
      {preview.initialStatus === 'Pending' ? (
        <p className="text-xs text-slate-600">{t('ההזמנה תיכנס כ{status} עד אישור מנהל האולם.', { status: STATUS_LABELS.Pending })}</p>
      ) : null}
      {preview.isAvailable ? (
        <Button onClick={() => onUse(toDraft(preview.courtId, preview.startLocal, preview.endLocal, preview.area))}>{t('המשך לאישור')}</Button>
      ) : (
        <div className="space-y-2 text-sm">
          <p className="font-semibold text-amber-900">{t('המגרש תפוס בזמן הזה.')}</p>
          {preview.alternatives.length > 0 ? (
            <ul className="flex flex-wrap gap-2">
              {preview.alternatives.map((alt) => (
                <li key={`${alt.courtId}-${alt.startLocal}`}>
                  <Button
                    variant="secondary"
                    className="min-h-9 px-3 py-1 text-sm"
                    onClick={() => onUse(toDraft(alt.courtId, alt.startLocal, alt.endLocal, alt.area))}
                  >
                    {courtWithArea(alt.courtName, alt.area)} · {timeRangeOf(alt.startLocal, alt.endLocal)}
                  </Button>
                </li>
              ))}
            </ul>
          ) : (
            <p>{t('אין חלופה פנויה באותו יום.')}</p>
          )}
        </div>
      )}
    </div>
  )
}

function Item({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs text-slate-500">{label}</dt>
      <dd className="font-semibold">{value}</dd>
    </div>
  )
}

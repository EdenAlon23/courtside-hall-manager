import type { CourtArea } from '../models/booking'
import { moveWithArrows } from '../utils/arrowKeys'
import { courtAreaLabel } from '../utils/bookingLabels'
import { CourtDiagram } from './CourtDiagram'
import { t } from '../i18n'

interface CourtAreaPickerProps {
  value: CourtArea
  onChange: (area: CourtArea) => void
  /** False for a court that is already small: only "full" is offered. */
  allowsHalf: boolean
  /** Areas known to be taken at the chosen time (shown striped and not selectable). */
  takenAreas?: CourtArea[]
}

const SELECTED = 'rgba(249, 115, 22, 0.55)'
const TAKEN = 'rgba(148, 163, 184, 0.35)'

/**
 * Pick how much of the court to rent by tapping the picture: the right half (A), the left half (B) or the whole court.
 * The halves are real buttons laid over the drawing, so keyboard and screen-reader users get the same choice.
 */
export function CourtAreaPicker({ value, onChange, allowsHalf, takenAreas = [] }: CourtAreaPickerProps) {
  const isTaken = (area: CourtArea) => takenAreas.includes(area)
  const fill = (half: 'HalfA' | 'HalfB') =>
    value === 'Full' || value === half ? SELECTED : isTaken(half) || isTaken('Full') ? TAKEN : 'transparent'

  const options: CourtArea[] = allowsHalf ? ['Full', 'HalfA', 'HalfB'] : ['Full']
  // One Tab stop for the group. If the chosen area just became taken, its button is disabled, so use the first free one.
  const tabStop = isTaken(value) ? options.find((area) => !isTaken(area)) : value

  return (
    <fieldset className="space-y-2">
      <legend className="mb-1 block text-sm font-medium">{t('כמה מהמגרש')}</legend>
      <CourtDiagram halfAFill={fill('HalfA')} halfBFill={fill('HalfB')} className="overflow-hidden rounded-xl ring-1 ring-slate-200">
        {allowsHalf ? (
          <div className="absolute inset-0 flex flex-row-reverse" dir="ltr">
            {(['HalfA', 'HalfB'] as const).map((half) => (
              <button
                key={half}
                type="button"
                aria-pressed={value === half}
                aria-label={courtAreaLabel(half)}
                disabled={isTaken(half)}
                onClick={() => onChange(value === half ? 'Full' : half)}
                className="flex flex-1 items-end justify-center pb-2 text-xs font-bold text-snow/90 outline-none focus-visible:ring-2 focus-visible:ring-brand-300 disabled:cursor-not-allowed"
              >
                <span className="rounded-full bg-night/70 px-2 py-0.5">
                  {courtAreaLabel(half)}
                  {isTaken(half) ? t(' · תפוס') : ''}
                </span>
              </button>
            ))}
          </div>
        ) : null}
      </CourtDiagram>
      <div className="flex flex-wrap gap-2" role="radiogroup" aria-label={t('כמה מהמגרש')} onKeyDown={moveWithArrows}>
        {options.map((area) => (
          <button
            key={area}
            type="button"
            role="radio"
            aria-checked={value === area}
            tabIndex={area === tabStop ? 0 : -1}
            disabled={isTaken(area)}
            onClick={() => onChange(area)}
            className="rounded-full px-3 py-1.5 text-sm font-semibold ring-1 ring-slate-300 transition aria-checked:bg-brand-600 aria-checked:text-snow aria-checked:ring-brand-600 disabled:opacity-40"
          >
            {courtAreaLabel(area)}
          </button>
        ))}
      </div>
      <p className="text-xs text-slate-500">
        {allowsHalf ? t('חצי מגרש עולה חצי מחיר, ושתי קבוצות יכולות להתאמן במקביל.') : t('המגרש הזה קטן ומוזמן רק בשלמותו.')}
      </p>
    </fieldset>
  )
}

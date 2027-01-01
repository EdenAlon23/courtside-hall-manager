import type { MouseEvent } from 'react'
import { Link } from 'react-router'
import { useAuth } from '../../hooks/useAuth'
import type { SlotPicker } from '../../hooks/useSlotSelection'
import { draftFromSelection, draftPath } from '../../utils/bookingDraft'
import { courtWithArea } from '../../utils/bookingLabels'
import { addMinutes, formatDuration, timeRange } from '../../utils/hallTime'
import type { SlotSelection } from '../../utils/slotSelection'
import { Button } from '../Button'
import { Icon } from '../Icon'
import { t } from '../../i18n'

/**
 * Sticky and not fixed: at the end of the page or dialog it has its own place, so it never hides the last rows.
 * On a phone the page's bar stops above the bottom navigation.
 */
const PLACEMENT = {
  page: 'bottom-[calc(4rem+env(safe-area-inset-bottom))] rounded-2xl bg-slate-50 p-3 shadow-xl ring-2 ring-brand-500 lg:bottom-4',
  dialog: 'bottom-0 -mx-5 -mb-5 border-t-2 border-brand-500 bg-slate-50 px-5 py-3',
} as const

interface SelectionBarProps {
  picker: SlotPicker
  placement: keyof typeof PLACEMENT
  onBook: (selection: SlotSelection) => void
}

const describe = (s: SlotSelection) =>
  [courtWithArea(s.courtName, s.area), timeRange(s.startTime, addMinutes(s.startTime, s.minutes)), formatDuration(s.minutes)].join(' · ')

/** What is selected and the way on: the booking form, or signing in first. */
export function SelectionBar({ picker, placement, onBook }: SelectionBarProps) {
  const { user } = useAuth()
  const { selection, wasLost } = picker

  const clear = (event: MouseEvent<HTMLButtonElement>) => {
    // The bar is about to disappear, so focus goes back to the hour the selection started at.
    const scope = event.currentTarget.closest('dialog') ?? document
    if (selection) scope.querySelector<HTMLElement>(`[data-slot="${selection.courtId} ${selection.startTime}"]`)?.focus()
    picker.clear()
  }

  return (
    <>
      {/* Always mounted, so that screen readers notice the text changing. */}
      <p role="status" className={wasLost ? 'rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200' : 'sr-only'}>
        {selection ? t('נבחר: {selection}', { selection: describe(selection) }) : wasLost ? t('השעות שבחרתם כבר לא פנויות. בחרו שעות אחרות.') : ''}
      </p>
      {selection ? (
        <div role="group" aria-label={t('השעות שנבחרו')} className={`sticky z-10 flex flex-wrap items-center justify-between gap-x-3 gap-y-2 ${PLACEMENT[placement]}`}>
          <p className="flex min-w-0 items-center gap-2 text-sm font-bold sm:text-base">
            <Icon name="check" className="size-5 text-brand-700" />
            <span className="min-w-0">{describe(selection)}</span>
          </p>
          <div className="ms-auto flex items-center gap-2">
            <Button variant="ghost" onClick={clear}>
              {t('ניקוי')}
            </Button>
            {user ? (
              <Button onClick={() => onBook(selection)}>{t('להזמנה')}</Button>
            ) : (
              <Link
                to="/login"
                state={{ from: draftPath(draftFromSelection(selection)) }}
                className="inline-flex min-h-11 items-center rounded-xl bg-brand-600 px-4 font-semibold text-snow shadow-glow hover:bg-brand-800"
              >
                {t('התחברו כדי להזמין')}
              </Link>
            )}
          </div>
        </div>
      ) : null}
    </>
  )
}

/** One line above the hours. */
export function SelectionHint() {
  return <p className="text-sm text-slate-600">{t('לחצו על שעה פנויה כדי לבחור אותה, ועל עוד שעה כדי לבחור טווח.')}</p>
}

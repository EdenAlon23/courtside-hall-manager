import { useRef, useState } from 'react'
import type { IsoDate } from '../models/booking'
import { isIsoDate } from '../utils/hallTime'
import { Button } from './Button'
import { Icon } from './Icon'
import { t } from '../i18n'

/** A calendar icon that opens the browser's own date picker. Where the browser cannot open it from a button, the field itself appears. */
export function DatePickerButton({ date, onChange }: { date: IsoDate; onChange: (date: IsoDate) => void }) {
  const inputRef = useRef<HTMLInputElement>(null)
  const buttonRef = useRef<HTMLButtonElement>(null)
  const [isFieldShown, setFieldShown] = useState(false)
  /** What is in the field while it is not a usable date yet, e.g. the year 0002 on the way to 2027. Only good for the day it started on. */
  const [draft, setDraft] = useState<{ value: string; from: IsoDate } | null>(null)

  const open = () => {
    try {
      const input = inputRef.current
      if (!input?.showPicker) throw new Error('showPicker is not supported')
      input.showPicker()
    } catch {
      // Not supported, or blocked (for example inside a cross-origin frame).
      setFieldShown(true)
    }
  }

  return (
    <div className="relative">
      {isFieldShown ? null : (
        <Button ref={buttonRef} variant="secondary" aria-label={t('בחירת תאריך')} className="w-11 px-0" onClick={open}>
          <Icon name="calendar" />
        </Button>
      )}
      <input
        ref={inputRef}
        type="date"
        value={draft?.from === date ? draft.value : date}
        autoFocus={isFieldShown}
        key={isFieldShown ? 'field' : 'hidden'}
        tabIndex={isFieldShown ? undefined : -1}
        aria-hidden={isFieldShown ? undefined : true}
        aria-label={t('בחירת תאריך')}
        onChange={(e) => {
          const { value } = e.target
          if (!isIsoDate(value)) return setDraft({ value, from: date })
          setDraft(null)
          onChange(value)
          // Some browsers focus the hidden field while its picker is open.
          if (!isFieldShown) buttonRef.current?.focus()
        }}
        onBlur={() => setDraft(null)}
        className={
          isFieldShown
            ? 'min-h-11 w-36 rounded-xl border border-slate-400 bg-white px-2 text-sm'
            : 'pointer-events-none absolute inset-0 size-full opacity-0'
        }
      />
    </div>
  )
}

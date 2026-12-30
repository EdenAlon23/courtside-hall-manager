import { useRef, useState } from 'react'
import type { IsoDate } from '../models/booking'
import { isIsoDate } from '../utils/hallTime'
import { Button } from './Button'
import { Icon } from './Icon'
import { t } from '../i18n'

/** A calendar icon that opens the browser's own date picker. Where the browser cannot open it from a button, the field itself appears. */
export function DatePickerButton({ date, onChange }: { date: IsoDate; onChange: (date: IsoDate) => void }) {
  const inputRef = useRef<HTMLInputElement>(null)
  const [isFieldShown, setFieldShown] = useState(false)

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
        <Button variant="secondary" aria-label={t('בחירת תאריך')} className="w-11 px-0" onClick={open}>
          <Icon name="calendar" />
        </Button>
      )}
      <input
        ref={inputRef}
        type="date"
        value={date}
        autoFocus={isFieldShown}
        key={isFieldShown ? 'field' : 'hidden'}
        tabIndex={isFieldShown ? undefined : -1}
        aria-hidden={isFieldShown ? undefined : true}
        aria-label={t('בחירת תאריך')}
        onChange={(e) => {
          if (isIsoDate(e.target.value)) onChange(e.target.value)
        }}
        className={
          isFieldShown
            ? 'min-h-11 w-36 rounded-xl border border-slate-300 bg-white px-2 text-sm'
            : 'pointer-events-none absolute inset-0 size-full opacity-0'
        }
      />
    </div>
  )
}

import { useId, useState } from 'react'
import { useHallSettings } from '../hooks/useCourts'
import {
  buildIcs,
  downloadIcs,
  googleCalendarUrl,
  googleMapsUrl,
  hallLocation,
  wazeUrl,
  whatsAppShareUrl,
  type CalendarEntry,
} from '../utils/externalLinks'
import { Button } from './Button'
import { Icon } from './Icon'
import { t } from '../i18n'

const CHIP =
  'inline-flex min-h-9 items-center gap-1.5 rounded-full px-3 py-1 text-xs font-semibold ring-1 ring-slate-300 transition hover:bg-slate-50 hover:ring-brand-500/60'

/** Links that leave the app open in a new tab; noreferrer so the external site doesn't learn which page sent the user. */
const EXTERNAL = { target: '_blank', rel: 'noopener noreferrer' } as const

/** "Navigate" buttons for the hall address. Renders nothing until the admin has set an address. */
export function DirectionsLinks({ className = '' }: { className?: string }) {
  const { data } = useHallSettings()
  const address = data?.address?.trim()
  if (!address) return null
  return (
    <div className={`flex flex-wrap items-center gap-2 ${className}`}>
      <a {...EXTERNAL} href={googleMapsUrl(address)} className={CHIP}>
        <span aria-hidden="true">📍</span> Google Maps
      </a>
      <a {...EXTERNAL} href={wazeUrl(address)} className={CHIP}>
        <span aria-hidden="true">🚗</span> Waze
      </a>
    </div>
  )
}

interface ShareActionsProps {
  entry: CalendarEntry
  /** Shown before the hall name in the location, e.g. the court. */
  place?: string | null | undefined
  /** First line of the WhatsApp message, e.g. "אימון · הפועל נוער". */
  heading: string
  /** Human date and time, e.g. "יום א׳, 20 בדצמבר · 18:00–19:30". */
  when: string
  /** Phones show only the icon, when the row already has several buttons. The name stays for screen readers. */
  compact?: boolean
}

/**
 * Add-to-calendar and share actions for one booking or event, behind one button. Put it last in a wrapping flex row:
 * the opened panel takes a full line under the row.
 */
export function ShareActions({ compact = false, ...details }: ShareActionsProps) {
  const [isOpen, setOpen] = useState(false)
  const panelId = useId()
  return (
    <>
      <Button
        variant="secondary"
        size="sm"
        className="ms-auto"
        aria-expanded={isOpen}
        aria-controls={isOpen ? panelId : undefined}
        onClick={() => setOpen(!isOpen)}
      >
        <Icon name="share" className="size-4" />
        <span className={compact ? 'sr-only sm:not-sr-only' : ''}>{t('שיתוף ויומן')}</span>
      </Button>
      {isOpen ? <SharePanel id={panelId} {...details} /> : null}
    </>
  )
}

function SharePanel({ id, entry, place, heading, when }: Omit<ShareActionsProps, 'compact'> & { id: string }) {
  const { data: hall } = useHallSettings()
  const location = hallLocation(hall?.name, hall?.address, place)
  const withLocation: CalendarEntry = { ...entry, location }
  const mapsLine = hall?.address ? `\n${t('ניווט: {url}', { url: googleMapsUrl(hall.address) })}` : ''
  const shareText = `🏀 ${heading}\n${when}\n${location}${mapsLine}`

  return (
    <div id={id} className="flex w-full flex-wrap items-center gap-2 pt-1" aria-label={t('הוספה ליומן ושיתוף')} role="group">
      <a {...EXTERNAL} href={googleCalendarUrl(withLocation)} className={CHIP}>
        <span aria-hidden="true">📅</span> {t('ליומן Google')}
      </a>
      <button
        type="button"
        className={CHIP}
        onClick={() => downloadIcs(`courtside-${entry.id.slice(0, 8)}.ics`, buildIcs([withLocation], hall?.name ?? 'Courtside'))}
      >
        <span aria-hidden="true">🗓️</span> {t('קובץ ליומן (iPhone/Outlook)')}
      </button>
      <a {...EXTERNAL} href={whatsAppShareUrl(shareText)} className={CHIP}>
        <span aria-hidden="true">💬</span> {t('שיתוף בוואטסאפ')}
      </a>
    </div>
  )
}

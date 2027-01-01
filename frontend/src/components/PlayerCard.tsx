import type { RosterEntry } from '../models/team'
import { formatPhone, telHref, whatsAppHref } from '../utils/phone'
import { MEMBER_ROLE_LABELS } from '../utils/teamLabels'
import { Button } from './Button'
import { Icon } from './Icon'
import { t } from '../i18n'

interface PlayerCardProps {
  player: RosterEntry
  canManage: boolean
  onEdit: (player: RosterEntry) => void
  onRemove: (player: RosterEntry) => void
}

const linkClass = 'inline-flex min-h-9 items-center gap-1.5 rounded-xl px-2.5 text-sm font-semibold ring-1 ring-slate-300 hover:bg-slate-50'

/**
 * One roster row: tap-to-call and WhatsApp links are plain URLs, so they work on any phone without integration.
 * With `contactHidden` the number is masked, so there is nothing to call, message or edit.
 */
export function PlayerCard({ player, canManage, onEdit, onRemove }: PlayerCardProps) {
  const contactHidden = player.contactHidden ?? false

  return (
    <li className="card flex flex-wrap items-center gap-3 rounded-2xl p-3 shadow-sm ring-1 ring-slate-200 sm:flex-nowrap">
      <span
        className="grid size-11 shrink-0 place-items-center rounded-full bg-slate-100 font-bold tabular-nums text-slate-700"
        aria-hidden="true"
      >
        {player.jerseyNumber ?? '–'}
      </span>
      <div className="min-w-0 flex-1 space-y-1">
        <p className="font-bold">
          {player.fullName}
          {player.role === 'Captain' ? (
            <span className="ms-2 rounded-full bg-brand-100 px-2 py-0.5 text-xs font-semibold text-brand-700">
              {MEMBER_ROLE_LABELS.Captain}
            </span>
          ) : null}
        </p>
        <p className="text-sm text-slate-600">
          {/* The number reads left-to-right in both languages; the paragraph keeps the page's alignment. */}
          <span dir="ltr">{formatPhone(player.phoneE164)}</span>
        </p>
        {contactHidden ? <p className="text-xs text-slate-600">{t('פרטי הקשר מוסתרים בחשבון הדמו')}</p> : null}
        <p className="flex flex-wrap gap-1.5 text-xs">
          {!player.consentMessaging ? <span className="rounded-full bg-amber-100 px-2 py-0.5 text-amber-900">{t('ללא הסכמה ל-SMS')}</span> : null}
          {player.hasAppAccount ? <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-emerald-800">{t('מחובר לאפליקציה')}</span> : null}
          {player.guardianName ? (
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-slate-700">{t('הורה: {name}', { name: player.guardianName ?? '' })}</span>
          ) : null}
          {player.otherTeams.length > 0 ? (
            <span className="rounded-full bg-slate-100 px-2 py-0.5 text-slate-700">{t('גם ב: {teams}', { teams: player.otherTeams.join(', ') })}</span>
          ) : null}
        </p>
      </div>
      <div className="flex w-full flex-wrap gap-1.5 sm:w-auto">
        {contactHidden ? null : (
          <>
            <a className={linkClass} href={telHref(player.phoneE164)} aria-label={t('חיוג ל{name}', { name: player.fullName })}>
              <Icon name="phone" className="size-4" />
              {t('חיוג')}
            </a>
            <a
              className={linkClass}
              href={whatsAppHref(player.phoneE164)}
              target="_blank"
              rel="noopener noreferrer"
              aria-label={t('WhatsApp ל{name}', { name: player.fullName })}
            >
              <Icon name="chat" className="size-4" />
              WhatsApp
            </a>
          </>
        )}
        {canManage ? (
          <>
            {contactHidden ? null : (
              <Button variant="secondary" size="sm" onClick={() => onEdit(player)}>
                {t('עריכה')}
              </Button>
            )}
            <Button variant="quietDanger" size="sm" className="ms-auto sm:ms-0" onClick={() => onRemove(player)}>
              {t('הסרה')}
            </Button>
          </>
        ) : null}
      </div>
    </li>
  )
}

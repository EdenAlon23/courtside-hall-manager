import { useEventRsvps } from '../hooks/useTeams'
import type { TeamEvent } from '../models/team'
import { RSVP_LABELS, RSVP_STYLES } from '../utils/teamLabels'
import { Button } from './Button'
import { Modal } from './Modal'
import { BallLoader } from './BallLoader'
import { t } from '../i18n'

/** Who answered what, with non-responders first so the coach sees who to chase. */
export function RsvpListDialog({ event, onClose }: { event: TeamEvent; onClose: () => void }) {
  const rsvps = useEventRsvps(event.id)

  return (
    <Modal title={`${t('מי מגיע')} · ${event.title}`} onClose={onClose}>
      {rsvps.isPending ? <BallLoader label={t('טוען…')} /> : null}
      {rsvps.isError ? <p className="text-sm text-red-700">{t('לא הצלחנו לטעון את התשובות.')}</p> : null}
      <ul className="divide-y divide-slate-100">
        {rsvps.data?.map((row) => (
          <li key={row.playerId} className="flex items-center justify-between py-2 text-sm">
            <span>{row.fullName}</span>
            <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${RSVP_STYLES[row.status ?? 'None']}`}>
              {row.status ? RSVP_LABELS[row.status] : t('לא ענה')}
            </span>
          </li>
        ))}
      </ul>
      <div className="flex justify-end">
        <Button variant="secondary" onClick={onClose}>
          {t('סגירה')}
        </Button>
      </div>
    </Modal>
  )
}

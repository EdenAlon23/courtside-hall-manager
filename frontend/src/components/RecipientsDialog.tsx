import { useMessageRecipients } from '../hooks/useTeams'
import type { Message } from '../models/team'
import { CHANNEL_LABELS, DELIVERY_LABELS, DELIVERY_STYLES } from '../utils/teamLabels'
import { Button } from './Button'
import { Modal } from './Modal'
import { BallLoader } from './BallLoader'
import { t } from '../i18n'

/** Delivery report per player and channel. Refreshes on its own while rows are still queued in the outbox. */
export function RecipientsDialog({ message, onClose }: { message: Message; onClose: () => void }) {
  const recipients = useMessageRecipients(message.id)

  return (
    <Modal title={t('סטטוס משלוח')} onClose={onClose}>
      <p className="line-clamp-3 rounded-xl bg-slate-50 p-3 text-sm whitespace-pre-line">{message.body}</p>
      {recipients.isPending ? <BallLoader label={t('טוען…')} /> : null}
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="text-start text-xs text-slate-500">
              <th className="py-1 text-start font-medium">{t('שחקן')}</th>
              <th className="py-1 text-start font-medium">{t('ערוץ')}</th>
              <th className="py-1 text-start font-medium">{t('סטטוס')}</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {recipients.data?.map((row) => (
              <tr key={row.id}>
                <td className="py-2">
                  {row.playerName}
                  {row.destination && row.channel !== 'InApp' ? (
                    <span className="block text-xs text-slate-500">
                      <span dir="ltr">{row.destination}</span>
                    </span>
                  ) : null}
                </td>
                <td className="py-2">{CHANNEL_LABELS[row.channel]}</td>
                <td className="py-2">
                  <span
                    className={`rounded-full px-2 py-0.5 text-xs font-semibold ${DELIVERY_STYLES[row.status]}`}
                    title={row.error ?? undefined}
                  >
                    {DELIVERY_LABELS[row.status]}
                  </span>
                  {row.readAt ? <span className="ms-1 text-xs text-emerald-700">{t('✓ נקרא')}</span> : null}
                  {row.status === 'Skipped' && row.error ? (
                    <span className="block text-xs text-slate-500">{skipReason(row.error)}</span>
                  ) : null}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="flex justify-end">
        <Button variant="secondary" onClick={onClose}>
          {t('סגירה')}
        </Button>
      </div>
    </Modal>
  )
}

function skipReason(error: string): string {
  if (error.includes('BR-06')) return t('אין הסכמה לקבלת הודעות')
  if (error.toLowerCase().includes('account')) return t('אין חשבון באפליקציה')
  if (error.toLowerCase().includes('mail')) return t('אין כתובת אימייל')
  return error
}

import { useState } from 'react'
import { useInbox, useMarkRead } from '../hooks/useTeams'
import type { InboxItem } from '../models/team'
import { formatHallDateTime } from '../utils/dateFormat'
import { BallLoader } from '../components/BallLoader'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

/** Player inbox: in-app copies of team messages. Opening an unread message marks it read (the coach sees "✓ read"). */
export function InboxPage() {
  const inbox = useInbox()
  const markRead = useMarkRead()
  const [openId, setOpenId] = useState<string | null>(null)
  const unread = inbox.data?.filter((m) => !m.isRead).length ?? 0

  const toggle = (item: InboxItem) => {
    setOpenId((current) => (current === item.id ? null : item.id))
    if (!item.isRead && !markRead.isPending) markRead.mutate(item.id)
  }

  return (
    <div className="space-y-5">
      <PageHeader
        title={
          <>
            {t('הודעות')}{' '}
        {unread > 0 ? <span className="rounded-full bg-brand-600 px-2 py-0.5 align-middle text-sm text-snow">{t('{count} חדשות', { count: unread })}</span> : null}
          </>
        }
      />
      {inbox.isPending ? <BallLoader label={t('טוען…')} /> : null}
      {inbox.isError ? <p className="text-red-700">{t('לא הצלחנו לטעון את ההודעות.')}</p> : null}
      {inbox.data?.length === 0 ? (
        <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין הודעות עדיין. הודעות מהמאמן יופיעו כאן.')}</p>
      ) : null}
      <ul className="space-y-2">
        {inbox.data?.map((item) => {
          const isOpen = openId === item.id
          return (
            <li key={item.id} className="card rounded-2xl shadow-sm ring-1 ring-slate-200">
              <button type="button" aria-expanded={isOpen} onClick={() => toggle(item)} className="w-full space-y-1 p-4 text-start">
                <span className="flex items-center gap-2 text-xs text-slate-500">
                  {!item.isRead ? <span className="size-2 rounded-full bg-brand-600" aria-label={t('לא נקראה')} /> : null}
                  {item.teamName ? `${item.teamName} · ` : ''}
                  {item.senderName} · {formatHallDateTime(item.createdAt)}
                </span>
                <span className={`block ${item.isRead ? '' : 'font-bold'}`}>{item.subject ?? item.body.slice(0, 60)}</span>
                {isOpen ? <span className="block pt-2 text-sm whitespace-pre-line text-slate-700">{item.body}</span> : null}
              </button>
            </li>
          )
        })}
      </ul>
    </div>
  )
}

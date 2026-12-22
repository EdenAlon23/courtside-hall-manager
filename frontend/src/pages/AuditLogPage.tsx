import { useState } from 'react'
import { BallLoader } from '../components/BallLoader'
import { Button } from '../components/Button'
import { FormAlert } from '../components/FormAlert'
import { SelectField } from '../components/SelectField'
import { useAuditLog } from '../hooks/useAudit'
import { useAuth } from '../hooks/useAuth'
import { isSharedDemoAccount } from '../models/auth'
import { AUDIT_ACTION_LABELS, AUDIT_FILTERS } from '../utils/auditLabels'
import { formatHallDateTime } from '../utils/dateFormat'
import { t } from '../i18n'

/**
 * The hall admin's view of the audit trail: who did what to personal data, when and from which address.
 * Read-only by design (the database itself rejects changes); opening it is recorded too.
 */
export function AuditLogPage() {
  const { user } = useAuth()
  const isDemo = user ? isSharedDemoAccount(user) : false
  const [action, setAction] = useState('')
  const [page, setPage] = useState(1)
  const log = useAuditLog(action, page, !isDemo)
  const totalPages = log.data ? Math.max(1, Math.ceil(log.data.totalCount / log.data.pageSize)) : 1

  return (
    <div className="space-y-6">
      <header className="space-y-1">
        <h1 className="text-2xl font-black sm:text-3xl">{t('יומן ביקורת')}</h1>
        <p className="text-sm text-slate-600">
          {t('כל פעולה על מידע אישי: מי, מה, מתי ומאיזו כתובת. אי אפשר לערוך או למחוק רשומות, והן נמחקות אוטומטית אחרי 12 חודשים.')}
        </p>
      </header>

      {isDemo ? (
        <p role="note" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
          {t('יומן הביקורת מציג פעילות וכתובות IP של משתמשים אמיתיים, ולכן הוא לא זמין בחשבון הדמו המשותף.')}
        </p>
      ) : (
        <>
          <div className="max-w-xs">
            <SelectField
              label={t('סוג פעולה')}
              value={action}
              options={AUDIT_FILTERS}
              onChange={(e) => {
                setAction(e.target.value)
                setPage(1)
              }}
            />
          </div>
          <FormAlert error={log.error} />
          {log.isPending ? <BallLoader label={t('טוען…')} /> : null}
          {log.data ? (
            log.data.items.length === 0 ? (
              <p className="text-sm text-slate-500">{t('אין רשומות.')}</p>
            ) : (
              <div className="card overflow-x-auto rounded-2xl ring-1 ring-slate-200">
                <table className="w-full text-sm">
                  <thead className="text-start text-xs text-slate-500">
                    <tr>
                      <th className="p-3 text-start font-medium">{t('מתי')}</th>
                      <th className="p-3 text-start font-medium">{t('מי')}</th>
                      <th className="p-3 text-start font-medium">{t('פעולה')}</th>
                      <th className="p-3 text-start font-medium">{t('פרטים')}</th>
                      <th className="p-3 text-start font-medium">{t('כתובת IP')}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {log.data.items.map((entry) => (
                      <tr key={entry.id} className="border-t border-slate-100 align-top">
                        <td className="whitespace-nowrap p-3 tabular-nums" dir="ltr">
                          {formatHallDateTime(entry.occurredAt)}
                        </td>
                        <td className="p-3">{entry.userName ?? (entry.userId ? t('משתמש לא ידוע') : t('מערכת / אנונימי'))}</td>
                        <td className="p-3 font-medium">{AUDIT_ACTION_LABELS[entry.action] ?? entry.action}</td>
                        <td className="max-w-xs break-all p-3 font-mono text-xs text-slate-500" dir="ltr">
                          {[entry.entityType, entry.entityId?.slice(0, 8), entry.details].filter(Boolean).join(' · ')}
                        </td>
                        <td className="whitespace-nowrap p-3 font-mono text-xs" dir="ltr">
                          {entry.ipAddress ?? '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )
          ) : null}
          {log.data && totalPages > 1 ? (
            <div className="flex items-center justify-between">
              <Button variant="ghost" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                {t('הקודם')}
              </Button>
              <span className="text-sm text-slate-500">{t('עמוד {page} מתוך {total}', { page, total: totalPages })}</span>
              <Button variant="ghost" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
                {t('הבא')}
              </Button>
            </div>
          ) : null}
        </>
      )}
    </div>
  )
}

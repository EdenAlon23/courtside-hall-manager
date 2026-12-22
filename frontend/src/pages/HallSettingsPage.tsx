import { useState } from 'react'
import { Link } from 'react-router'
import { useHallSettings, useUpdateHallSettings } from '../hooks/useCourts'
import { BallLoader } from '../components/BallLoader'
import { Button } from '../components/Button'
import { DemoReadOnlyNote } from '../components/DemoReadOnlyNote'
import { DirectionsLinks } from '../components/ExternalLinks'
import { HallSettingsFormDialog } from '../components/HallSettingsFormDialog'
import { SuccessNotice } from '../components/SuccessNotice'
import { useAuth } from '../hooks/useAuth'
import { isSharedDemoAccount } from '../models/auth'
import { timeRange } from '../utils/hallTime'
import { t } from '../i18n'

const hhmm = (time: string | null) => time?.slice(0, 5) ?? '—'

/** Admin-only (route guard). Shows the hall rules and edits them in a dialog. */
export function HallSettingsPage() {
  const { user } = useAuth()
  const isDemo = user ? isSharedDemoAccount(user) : false
  const { data, isPending, isError } = useHallSettings()
  const update = useUpdateHallSettings()
  const [isEditing, setIsEditing] = useState(false)
  const [saved, setSaved] = useState(false)

  if (isPending) return <BallLoader label={t('טוען…')} />
  if (isError)
    return (
      <p role="alert" className="text-red-700">
        {t('לא הצלחנו לטעון את ההגדרות.')}
      </p>
    )

  const rows: [string, string][] = [
    [t('שם האולם'), data.name],
    [t('כתובת'), data.address || t('לא הוגדרה')],
    [t('שעות פעילות'), timeRange(hhmm(data.openTime), hhmm(data.closeTime))],
    [t('יחידת זמן'), t('{count} דקות', { count: data.slotMinutes })],
    [t('הזמנה מינימלית'), t('{count} דקות', { count: data.minBookingMinutes })],
    [t('ביטול ללא חיוב עד'), t('{count} שעות לפני', { count: data.cancellationHours })],
    [t('שעות שיא'), data.peakStart ? `${hhmm(data.peakStart)}–${hhmm(data.peakEnd)}` : t('אין')],
    [t('אישור מנהל להזמנות'), data.requiresApproval ? t('כן') : t('לא')],
  ]

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-extrabold">{t('הגדרות אולם')}</h1>
        <div className="flex items-center gap-2">
          <Link
            to="/admin/users"
            className="rounded-full px-3 py-1 text-sm font-semibold text-brand-700 ring-1 ring-brand-200 hover:bg-brand-50"
          >
            {t('ניהול משתמשים')}
          </Link>
          {isDemo ? null : (
            <Button
              onClick={() => {
                update.reset()
                setSaved(false)
                setIsEditing(true)
              }}
            >
              {t('עריכה')}
            </Button>
          )}
        </div>
      </div>
      {isDemo ? <DemoReadOnlyNote /> : null}
      {saved ? <SuccessNotice message={t('ההגדרות נשמרו.')} onClose={() => setSaved(false)} /> : null}
      <dl className="divide-y divide-slate-200 card rounded-2xl ring-1 ring-slate-200">
        {rows.map(([label, value]) => (
          <div key={label} className="flex justify-between gap-4 px-5 py-3 text-sm">
            <dt className="text-slate-600">{label}</dt>
            <dd className="text-end font-semibold">{value}</dd>
          </div>
        ))}
      </dl>
      <DirectionsLinks />
      {isEditing ? (
        <HallSettingsFormDialog
          settings={data}
          isSaving={update.isPending}
          error={update.error}
          onClose={() => setIsEditing(false)}
          onSave={(request) =>
            update.mutate(request, {
              onSuccess: () => {
                setIsEditing(false)
                setSaved(true)
              },
            })
          }
        />
      ) : null}
    </div>
  )
}

import { useState } from 'react'
import { BookCourtLink } from '../components/booking/BookCourtLink'
import { BookingFlowDialog, BookingNotice } from '../components/booking/BookingFlowViews'
import { CourtWindow } from '../components/booking/CourtWindow'
import { Button } from '../components/Button'
import { CourtFormDialog } from '../components/CourtFormDialog'
import { DemoReadOnlyNote } from '../components/DemoReadOnlyNote'
import { useAuth } from '../hooks/useAuth'
import { useBookingFlow } from '../hooks/useBookingFlow'
import { isSharedDemoAccount } from '../models/auth'
import { useCourts, useDeleteCourt, useSaveCourt } from '../hooks/useCourts'
import type { Court } from '../models/court'
import { formatShekels } from '../utils/currency'
import { todayInHall } from '../utils/hallTime'
import { Icon } from '../components/Icon'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

/** The courts and their prices. Pressing a card opens that court's free hours; editing is a separate button. */
export function CourtsPage() {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  // The shared demo admin may look but not change (the server refuses it too).
  const canEdit = isAdmin && !(user && isSharedDemoAccount(user))
  const { data: courts, isPending, isError } = useCourts(isAdmin)
  const saveCourt = useSaveCourt()
  const deleteCourt = useDeleteCourt()
  const flow = useBookingFlow()
  const [openCourt, setOpenCourt] = useState<Court | null>(null)
  const [editing, setEditing] = useState<Court | 'new' | null>(null)

  return (
    <div className="space-y-6">
      <PageHeader
        title={t('מגרשים')}
        actions={
          <>
            {canEdit ? (
              <Button variant="secondary" onClick={() => setEditing('new')}>
                {t('+ מגרש חדש')}
              </Button>
            ) : null}
            <BookCourtLink />
          </>
        }
      />
      <BookingNotice flow={flow} />
      {isAdmin && !canEdit ? <DemoReadOnlyNote /> : null}

      {isPending ? (
        <ul className="grid gap-4 sm:grid-cols-2" aria-hidden="true">
          {[0, 1, 2].map((i) => (
            <li key={i} className="h-28 animate-pulse rounded-2xl bg-slate-200" />
          ))}
        </ul>
      ) : isError ? (
        <p role="alert" className="text-red-700">
          {t('לא הצלחנו לטעון את המגרשים.')}
        </p>
      ) : courts.length === 0 ? (
        <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('עדיין אין מגרשים.')}</p>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2">
          {courts.map((court) => (
            <li key={court.id} className="relative space-y-2 card rounded-2xl p-5 shadow-sm ring-1 ring-slate-200 transition hover:ring-brand-500/60">
              <div className="flex items-start justify-between gap-2">
                <h2 className="min-w-0 text-lg font-bold">
                  {/* The button covers the whole card, and its name is only the court's. */}
                  <button
                    type="button"
                    aria-haspopup="dialog"
                    onClick={() => setOpenCourt(court)}
                    className="text-start outline-none after:absolute after:inset-0 after:rounded-2xl focus-visible:after:ring-2 focus-visible:after:ring-brand-500"
                  >
                    {court.name}
                    <span className="sr-only">: {t('שעות פנויות והזמנה')}</span>
                  </button>
                </h2>
                {!court.isActive ? <span className="rounded-full bg-slate-200 px-2 py-0.5 text-xs">{t('לא פעיל')}</span> : null}
              </div>
              {court.description ? <p className="text-sm text-slate-600">{court.description}</p> : null}
              <p className="text-sm">
                <span className="font-semibold">{formatShekels(court.hourlyRate)}</span> {t('לשעה')}
                {court.peakHourlyRate ? <span className="text-slate-500"> · {t('שעות שיא')} {formatShekels(court.peakHourlyRate)}</span> : null}
              </p>
              <p aria-hidden="true" className="flex items-center gap-1 text-sm font-semibold text-brand-700">
                {t('שעות פנויות והזמנה')}
                <Icon name="chevronEnd" className="size-4 rtl:rotate-180" />
              </p>
              {canEdit ? (
                <div className="relative z-1 flex w-fit gap-2 pt-1">
                  <Button variant="secondary" className="text-sm" onClick={() => setEditing(court)}>
                    {t('עריכה')}
                  </Button>
                  <Button
                    variant="ghost"
                    className="text-sm text-red-700"
                    isLoading={deleteCourt.isPending && deleteCourt.variables === court.id}
                    onClick={() => deleteCourt.mutate(court.id)}
                  >
                    {t('מחיקה')}
                  </Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}

      {openCourt ? (
        <CourtWindow court={openCourt} date={todayInHall()} flow={flow} onClose={() => setOpenCourt(null)} />
      ) : null}
      <BookingFlowDialog flow={flow} />

      {editing ? (
        <CourtFormDialog
          court={editing === 'new' ? null : editing}
          isSaving={saveCourt.isPending}
          error={saveCourt.error}
          onClose={() => {
            setEditing(null)
            saveCourt.reset()
          }}
          onSave={(request) =>
            saveCourt.mutate({ id: editing === 'new' ? undefined : editing.id, request }, { onSuccess: () => setEditing(null) })
          }
        />
      ) : null}
    </div>
  )
}

import { useState } from 'react'
import { Link } from 'react-router'
import { PaymentDialog } from '../components/PaymentDialog'
import { useOutstandingReport, useRecordPayment } from '../hooks/useBookings'
import type { OutstandingRow } from '../models/booking'
import { formatShekels } from '../utils/currency'
import { dateOf, formatDayHeading, timeOf } from '../utils/hallTime'
import { Button } from '../components/Button'
import { BallLoader } from '../components/BallLoader'
import { t } from '../i18n'

/** Admin debt report (bookings not fully paid, including late cancellations) with inline payment recording. */
export function PaymentsPage() {
  const report = useOutstandingReport()
  const pay = useRecordPayment()
  const [row, setRow] = useState<OutstandingRow | null>(null)

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-extrabold">{t('תשלומים פתוחים')}</h1>
        <Link
          to="/admin/utilization"
          className="min-h-9 rounded-full px-3 py-1 text-sm font-semibold text-brand-700 ring-1 ring-brand-200 hover:bg-brand-50"
        >
          {t('דוח ניצולת')}
        </Link>
      </div>

      {report.isPending ? <BallLoader label={t('טוען…')} /> : null}
      {report.isError ? (
        <p role="alert" className="text-red-700">
          {t('לא הצלחנו לטעון את הדוח.')}
        </p>
      ) : null}

      {report.data ? (
        <>
          <p className="card rounded-2xl p-4 text-lg shadow-sm ring-1 ring-slate-200">
            {t('סה"כ חוב פתוח:')} <span className="font-extrabold text-brand-700">{formatShekels(report.data.totalOutstanding)}</span>
            <span className="ms-2 text-sm text-slate-500">({t('{count} הזמנות', { count: report.data.rows.length })})</span>
          </p>
          {report.data.rows.length === 0 ? <p className="text-slate-600">{t('אין חובות פתוחים.')}</p> : null}
          <ul className="space-y-2">
            {report.data.rows.map((r) => (
              <li
                key={r.bookingId}
                className="flex flex-col gap-2 card rounded-2xl p-4 shadow-sm ring-1 ring-slate-200 sm:flex-row sm:items-center"
              >
                <div className="flex-1 space-y-0.5">
                  <p className="font-bold">
                    {r.teamName ?? r.bookedByName} · {r.courtName}
                  </p>
                  <p className="text-sm text-slate-600">
                    {formatDayHeading(dateOf(r.startLocal))} · {timeOf(r.startLocal)}
                    {r.isLateCancellation ? t(' · ביטול מאוחר') : ''}
                  </p>
                </div>
                <p className="text-sm">
                  {t('מחיר {price} · שולם {paid}', { price: formatShekels(r.price), paid: formatShekels(r.paid) })} ·{' '}
                  <span className="font-bold text-red-700">{t('יתרה {amount}', { amount: formatShekels(r.outstanding) })}</span>
                </p>
                <Button
                  variant="secondary"
                  className="min-h-9 py-1 text-sm"
                  onClick={() => {
                    pay.reset()
                    setRow(r)
                  }}
                >
                  {t('רישום תשלום')}
                </Button>
              </li>
            ))}
          </ul>
        </>
      ) : null}

      {row ? (
        <PaymentDialog
          title={`${t('תשלום')} · ${row.teamName ?? row.bookedByName}`}
          outstanding={row.outstanding}
          isSaving={pay.isPending}
          error={pay.error}
          onSubmit={(request) => pay.mutate({ id: row.bookingId, request }, { onSuccess: () => setRow(null) })}
          onClose={() => setRow(null)}
        />
      ) : null}
    </div>
  )
}

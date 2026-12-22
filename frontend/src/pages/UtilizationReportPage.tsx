import { useState } from 'react'
import { BallLoader } from '../components/BallLoader'
import { FormAlert } from '../components/FormAlert'
import { SelectField } from '../components/SelectField'
import { UtilizationHeatmap } from '../components/UtilizationHeatmap'
import { useCourts } from '../hooks/useCourts'
import { useUtilizationReport } from '../hooks/useReports'
import { DAY_LABELS, todayInHall } from '../utils/hallTime'
import {
  buildHeatmap,
  findBusiestAndQuietest,
  formatHours,
  formatUtilization,
  hourRangeLabel,
  utilizationRanges,
  type UtilizationRangeKey,
} from '../utils/utilizationReport'
import { t } from '../i18n'

const ALL_COURTS = ''

/**
 * Admin-only utilization report (PRD B8): how full the hall is by court, weekday and hour, to find the dead hours.
 * Linked from the top of the payments page; it has no link in the main navigation.
 */
export function UtilizationReportPage() {
  const ranges = utilizationRanges(todayInHall())
  const [rangeKey, setRangeKey] = useState<UtilizationRangeKey>('last30')
  const [courtId, setCourtId] = useState(ALL_COURTS)
  const range = ranges.find((r) => r.key === rangeKey) ?? (ranges[1] as (typeof ranges)[number])

  const courts = useCourts(false)
  const report = useUtilizationReport(range.from, range.to, courtId || null)

  const heatmap = report.data ? buildHeatmap(report.data.cells) : null
  const { busiest, quietest } = report.data ? findBusiestAndQuietest(report.data.cells) : { busiest: null, quietest: null }
  const hasBookings = (report.data?.total.bookedHours ?? 0) > 0

  return (
    <div className="space-y-6">
      <header className="space-y-1">
        <h1 className="text-2xl font-black sm:text-3xl">{t('דוח ניצולת')}</h1>
        <p className="text-sm text-slate-600">{t('כמה מהזמן הפתוח של האולם מנוצל, לפי מגרש, יום ושעה - כדי לאתר את השעות המתות.')}</p>
      </header>

      <div className="flex flex-wrap items-end gap-4">
        <div role="group" aria-label={t('טווח תאריכים')} className="flex flex-wrap gap-1 rounded-2xl bg-slate-100 p-1">
          {ranges.map((r) => (
            <button
              key={r.key}
              type="button"
              aria-pressed={rangeKey === r.key}
              onClick={() => setRangeKey(r.key)}
              className="min-h-9 rounded-xl px-3 text-sm font-semibold text-slate-600 transition aria-pressed:bg-white aria-pressed:text-brand-700 aria-pressed:shadow-sm"
            >
              {r.label}
            </button>
          ))}
        </div>
        <div className="max-w-xs flex-1">
          <SelectField
            label={t('מגרש')}
            value={courtId}
            onChange={(e) => setCourtId(e.target.value)}
            options={[{ value: ALL_COURTS, label: t('כל המגרשים') }, ...(courts.data ?? []).map((c) => ({ value: c.id, label: c.name }))]}
          />
        </div>
      </div>

      <FormAlert error={report.error} />
      {report.isPending ? <BallLoader label={t('טוען את הדוח…')} /> : null}

      {report.data ? (
        <>
          {!hasBookings ? (
            <p role="status" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900 ring-1 ring-amber-200">
              {t('אין הזמנות מאושרות בטווח הזה.')}
            </p>
          ) : null}

          <section className="card grid gap-4 rounded-2xl p-4 shadow-sm ring-1 ring-slate-200 sm:grid-cols-[auto_1fr] sm:items-center">
            <div>
              <p className="text-sm text-slate-500">{t('ניצולת כוללת')}</p>
              <p className="font-display text-3xl font-black text-brand-700">{formatUtilization(report.data.total.utilization)}</p>
              <p className="text-xs text-slate-500">
                {t('{booked} מתוך {available} שעות פתוחות הוזמנו', {
                  booked: formatHours(report.data.total.bookedHours),
                  available: formatHours(report.data.total.availableHours),
                })}
              </p>
            </div>
            {busiest && quietest && hasBookings ? (
              <p className="text-sm text-slate-700">
                {t('השעה העמוסה ביותר היא {busyDay} {busyHour} ({busyPct}), והשקטה ביותר היא {quietDay} {quietHour} ({quietPct}).', {
                  busyDay: DAY_LABELS[busiest.dayOfWeek],
                  busyHour: hourRangeLabel(busiest.hour),
                  busyPct: formatUtilization(busiest.utilization),
                  quietDay: DAY_LABELS[quietest.dayOfWeek],
                  quietHour: hourRangeLabel(quietest.hour),
                  quietPct: formatUtilization(quietest.utilization),
                })}
              </p>
            ) : null}
          </section>

          <section aria-labelledby="utilization-by-court" className="space-y-2">
            <h2 id="utilization-by-court" className="text-lg font-bold">
              {t('ניצולת לפי מגרש')}
            </h2>
            <ul className="grid gap-2 sm:grid-cols-2">
              {report.data.courts.map((c) => (
                <li key={c.courtId} className="card flex items-center justify-between gap-3 rounded-xl p-3 ring-1 ring-slate-200">
                  <span className="font-medium">{c.courtName}</span>
                  <span className="font-mono text-sm tabular-nums">
                    <span className="font-bold">{formatUtilization(c.utilization)}</span>{' '}
                    <span className="text-xs text-slate-500">
                      ({t('{booked} מתוך {available} שע׳', { booked: formatHours(c.bookedHours), available: formatHours(c.availableHours) })})
                    </span>
                  </span>
                </li>
              ))}
            </ul>
          </section>

          {heatmap ? (
            <section aria-labelledby="utilization-heatmap" className="space-y-2">
              <h2 id="utilization-heatmap" className="text-lg font-bold">
                {t('מפת חום: יום ושעה')}
              </h2>
              <UtilizationHeatmap heatmap={heatmap} />
            </section>
          ) : null}
        </>
      ) : null}
    </div>
  )
}

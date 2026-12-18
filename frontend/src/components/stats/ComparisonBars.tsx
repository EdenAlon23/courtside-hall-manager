import type { ComparisonRow } from '../../utils/twins'
import { t } from '../../i18n'

interface ComparisonBarsProps {
  rows: ComparisonRow[]
  oursLabel: string
  theirsLabel: string
}

const show = (row: ComparisonRow, value: number | null) => (value === null ? '—' : row.isPct ? `${value.toFixed(1)}%` : value.toFixed(1))

/** Two bars per stat on a shared scale: orange for ours, cyan for the NBA side. Bars grow in on open. */
export function ComparisonBars({ rows, oursLabel, theirsLabel }: ComparisonBarsProps) {
  return (
    <div className="space-y-2.5">
      <div className="flex items-center gap-4 text-xs text-slate-500">
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-full bg-brand-500" aria-hidden="true" />
          {oursLabel}
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-full bg-cyan-300" aria-hidden="true" />
          {theirsLabel}
        </span>
      </div>
      <dl className="space-y-2">
        {rows.map((row, index) => (
          <div key={row.key} className="grid grid-cols-[6.5rem_1fr] items-center gap-x-3 gap-y-0.5 text-xs sm:grid-cols-[8rem_1fr]">
            <dt className="row-span-2 font-semibold text-slate-600">{row.label}</dt>
            <dd className="flex items-center gap-2">
              <span className="h-2 flex-1 overflow-hidden rounded-full bg-slate-100">
                <span
                  className="twin-bar block h-full rounded-full bg-brand-500"
                  style={{ width: `${row.ours === null ? 0 : (row.ours / row.max) * 100}%`, animationDelay: `${index * 60}ms` }}
                />
              </span>
              <span
                className="w-12 text-end font-mono tabular-nums"
                aria-label={t('{side}: {value}', { side: oursLabel, value: show(row, row.ours) })}
              >
                {show(row, row.ours)}
              </span>
            </dd>
            <dd className="flex items-center gap-2">
              <span className="h-2 flex-1 overflow-hidden rounded-full bg-slate-100">
                <span
                  className="twin-bar block h-full rounded-full bg-cyan-300"
                  style={{ width: `${row.theirs === null ? 0 : (row.theirs / row.max) * 100}%`, animationDelay: `${index * 60 + 30}ms` }}
                />
              </span>
              <span
                className="w-12 text-end font-mono tabular-nums"
                aria-label={t('{side}: {value}', { side: theirsLabel, value: show(row, row.theirs) })}
              >
                {show(row, row.theirs)}
              </span>
            </dd>
          </div>
        ))}
      </dl>
    </div>
  )
}

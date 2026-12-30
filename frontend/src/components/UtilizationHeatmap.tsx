import { DAY_LABELS } from '../utils/hallTime'
import { formatUtilization, formatUtilizationCompact, hourRangeLabel, type HeatmapGrid } from '../utils/utilizationReport'
import { t } from '../i18n'

/**
 * Weekday x hour utilization table. The color is only a reinforcement: every cell also prints its percentage as
 * text, and a screen reader hears the day, hour range and percentage together.
 */
export function UtilizationHeatmap({ heatmap }: { heatmap: HeatmapGrid }) {
  if (heatmap.days.length === 0 || heatmap.hours.length === 0) return null

  return (
    <div
      className="card overflow-x-auto rounded-2xl p-2 ring-1 ring-slate-200"
      // On a phone the table is wider than the screen: focusable, so the arrow keys can scroll it.
      tabIndex={0}
      role="region"
      aria-label={t('ניצולת לפי יום בשבוע ושעה')}
    >
      <table className="w-full border-separate border-spacing-1 text-center text-xs">
        <caption className="sr-only">{t('ניצולת לפי יום בשבוע ושעה')}</caption>
        <thead>
          <tr>
            <th scope="col" className="p-1">
              <span className="sr-only">{t('יום / שעה')}</span>
            </th>
            {heatmap.hours.map((hour) => (
              <th key={hour} scope="col" className="min-w-10 p-1 font-mono font-medium text-slate-500">
                <span aria-hidden="true">{String(hour).padStart(2, '0')}</span>
                <span className="sr-only">{hourRangeLabel(hour)}</span>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {heatmap.days.map((day) => (
            <tr key={day}>
              <th scope="row" className="whitespace-nowrap p-1 text-end font-medium">
                {DAY_LABELS[day]}
              </th>
              {heatmap.hours.map((hour) => {
                const cell = heatmap.cellAt(day, hour)
                const utilization = cell?.utilization ?? 0
                return (
                  <td
                    key={hour}
                    className="min-w-10 rounded-lg p-1 font-mono tabular-nums"
                    style={cell ? { backgroundColor: `rgb(249 115 22 / ${Math.min(0.08 + utilization * 0.7, 0.78).toFixed(2)})` } : undefined}
                    aria-label={`${DAY_LABELS[day]} ${hourRangeLabel(hour)}: ${formatUtilization(utilization)}`}
                  >
                    {cell ? formatUtilizationCompact(utilization) : '–'}
                  </td>
                )
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

import type { StatAverages } from '../../models/stats'
import { headline } from '../../utils/boxScore'

/** Four headline numbers in mono-labelled tiles (points highlighted). */
export function StatTiles({ averages, tone = 'brand' }: { averages: StatAverages; tone?: 'brand' | 'cyan' }) {
  return (
    <dl className="grid grid-cols-4 gap-1.5">
      {headline(averages).map((tile, i) => (
        <div
          key={tile.key}
          className={`rounded-xl px-1.5 py-2 text-center ring-1 ${
            i === 0
              ? tone === 'brand'
                ? 'bg-brand-500/10 ring-brand-500/40'
                : 'bg-cyan-400/10 ring-cyan-400/40'
              : 'bg-slate-50 ring-slate-200'
          }`}
        >
          <dt className="ltr:font-mono text-[10px] font-semibold ltr:tracking-wider text-slate-500 ltr:uppercase">{tile.label}</dt>
          <dd
            className={`font-display text-lg font-black tabular-nums ${i === 0 ? (tone === 'brand' ? 'text-brand-300' : 'text-cyan-300') : ''}`}
          >
            {tile.value}
          </dd>
        </div>
      ))}
    </dl>
  )
}

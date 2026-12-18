import { t } from '../../i18n'

interface SimilarityRingProps {
  value: number
  size?: 'sm' | 'lg'
}

/** An animated ring that fills to the similarity score (0-100). The number is the accessible label. */
export function SimilarityRing({ value, size = 'lg' }: SimilarityRingProps) {
  const pct = Math.max(0, Math.min(100, value))
  const hue = pct >= 70 ? 'stroke-cyan-300' : pct >= 50 ? 'stroke-brand-500' : 'stroke-slate-400'
  return (
    <div
      role="img"
      aria-label={t('{value}% דמיון', { value: pct.toFixed(0) })}
      className={`relative inline-grid shrink-0 place-items-center ${size === 'lg' ? 'size-24' : 'size-12'}`}
    >
      <svg viewBox="0 0 40 40" className="absolute inset-0 -rotate-90 rtl:scale-x-[-1]" aria-hidden="true">
        <circle cx="20" cy="20" r="17" pathLength={100} className="fill-none stroke-slate-200" strokeWidth={size === 'lg' ? 3 : 4} />
        <circle
          cx="20"
          cy="20"
          r="17"
          pathLength={100}
          strokeDasharray="100"
          strokeDashoffset={100 - pct}
          strokeLinecap="round"
          strokeWidth={size === 'lg' ? 3 : 4}
          className={`twin-ring fill-none ${hue}`}
        />
      </svg>
      <span aria-hidden="true" className={`font-display font-black tabular-nums ${size === 'lg' ? 'text-2xl' : 'text-xs'}`}>
        {pct.toFixed(0)}
        <span className={size === 'lg' ? 'text-sm' : 'text-[9px]'}>%</span>
      </span>
    </div>
  )
}

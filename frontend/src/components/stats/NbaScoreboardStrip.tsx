import { useScoreboard } from '../../hooks/useStats'
import type { NbaGame } from '../../models/stats'
import { formatHallDateTime } from '../../utils/dateFormat'
import { NbaLogo } from './NbaHeadshot'
import { t } from '../../i18n'

/** Today's NBA games from the live scoreboard; live games pulse and refresh every 30 seconds. */
export function NbaScoreboardStrip() {
  const board = useScoreboard()
  const games = board.data?.games ?? []
  if (board.isPending) return <div className="h-20 animate-pulse rounded-2xl bg-slate-100" aria-hidden="true" />
  if (!board.data?.available) return <p className="text-sm text-slate-500">{t('תוצאות ה-NBA לא זמינות כרגע.')}</p>
  if (games.length === 0) return <p className="text-sm text-slate-500">{t('אין היום משחקי NBA.')}</p>

  const live = games.filter((g) => g.state === 'in').length
  return (
    <section aria-label={t('משחקי ה-NBA היום')} className="space-y-2">
      <h2 className="flex items-center gap-2 ltr:font-mono text-xs font-semibold ltr:tracking-widest text-slate-500 ltr:uppercase">
        {live > 0 ? <span className="live-dot size-2 rounded-full bg-red-500" aria-hidden="true" /> : null}
        {live > 0 ? t('NBA בלייב · {count} משחקים עכשיו', { count: live }) : t('NBA היום')}
      </h2>
      <ul className="-mx-4 flex snap-x gap-2 overflow-x-auto px-4 pb-1">
        {games.map((game) => (
          <GameChip key={game.id} game={game} />
        ))}
      </ul>
    </section>
  )
}

function GameChip({ game }: { game: NbaGame }) {
  const isLive = game.state === 'in'
  const status = game.state === 'pre' ? formatHallDateTime(game.startUtc) : isLive ? game.detail : t('סיום')
  return (
    <li
      className={`card min-w-[10.5rem] snap-start rounded-2xl p-3 ring-1 ${isLive ? 'ring-red-500/50 shadow-[0_0_18px_rgb(239_68_68/0.18)]' : 'ring-slate-200'}`}
    >
      <p
        dir="ltr"
        className={`mb-1.5 text-center ltr:font-mono text-[10px] font-semibold ltr:tracking-wider ltr:uppercase ${isLive ? 'text-red-400' : 'text-slate-500'}`}
      >
        {status}
      </p>
      {[game.away, game.home].map((team) => (
        <div
          key={team.abbreviation}
          dir="ltr"
          className={`flex items-center gap-2 ${game.state === 'post' && !team.winner ? 'opacity-60' : ''}`}
        >
          <NbaLogo abbreviation={team.abbreviation} />
          <span className="font-mono text-sm font-bold">{team.abbreviation}</span>
          <span className="ms-auto font-display text-lg font-black tabular-nums">{team.score ?? ''}</span>
        </div>
      ))}
    </li>
  )
}

import { useState } from 'react'
import { Basketball } from '../components/Basketball'
import { BallLoader } from '../components/BallLoader'
import { NbaScoreboardStrip } from '../components/stats/NbaScoreboardStrip'
import { NbaHeadshot, NbaLogo } from '../components/stats/NbaHeadshot'
import { PlayerBadge } from '../components/stats/PlayerBadge'
import { SimilarityRing } from '../components/stats/SimilarityRing'
import { PlayerTwinDialog, TeamTwinDialog } from '../components/stats/TwinDialogs'
import { TeamAvatar } from '../components/TeamAvatar'
import { useTwins } from '../hooks/useStats'
import type { PlayerTwin, TeamTwin } from '../models/stats'
import { formatAvg, formatPct, STAT_LABELS } from '../utils/boxScore'
import { formatHallDateTime } from '../utils/dateFormat'
import { sortPlayers, type PlayerSort } from '../utils/twins'
import { t } from '../i18n'

type View = 'players' | 'teams'

const SORTS: { key: PlayerSort; label: string }[] = [
  { key: 'points', label: STAT_LABELS.points.short },
  { key: 'rebounds', label: STAT_LABELS.rebounds.short },
  { key: 'assists', label: STAT_LABELS.assists.short },
  { key: 'similarity', label: t('דמיון') },
]

/**
 * The players table: each of our players (and teams) next to the NBA player (and team) whose statistical profile is closest.
 * Data: our box scores + ESPN season averages, matched on the server. Tapping a row opens the animated face-off.
 */
export function StatsPage() {
  const twins = useTwins()
  const [view, setView] = useState<View>('players')
  const [sort, setSort] = useState<PlayerSort>('points')
  const [openPlayer, setOpenPlayer] = useState<PlayerTwin | null>(null)
  const [openTeam, setOpenTeam] = useState<TeamTwin | null>(null)

  return (
    <div className="space-y-6">
      <header className="relative overflow-hidden rounded-3xl p-5 ring-1 ring-cyan-400/20 stats-hero">
        <div className="relative z-10 space-y-2 pe-20">
          <p className="ltr:font-mono text-xs font-semibold ltr:tracking-[0.25em] text-cyan-300 ltr:uppercase">{t('הטבלה · מול ה-NBA')}</p>
          <h1 className="font-display text-3xl font-black">{t('למי אתם הכי דומים ב-NBA?')}</h1>
          <p className="max-w-prose text-sm text-slate-600">
            {t('הסטטיסטיקה מהמשחקים שלכם מושווית לנתוני העונה של כל שחקני ה-NBA. לחצו על שחקן כדי לראות את ההשוואה המלאה.')}
          </p>
          {twins.data?.nbaAvailable ? (
            <p className="font-mono text-[11px] text-slate-500">
              {t('NBA {season} · עודכן {time}', {
                season: twins.data.nbaSeason ?? '',
                time: twins.data.nbaUpdatedAt ? formatHallDateTime(twins.data.nbaUpdatedAt) : '',
              })}
            </p>
          ) : null}
        </div>
        <span aria-hidden="true" className="stats-ball absolute end-5 top-6 size-16 rounded-full">
          <Basketball className="size-full" />
        </span>
      </header>

      <NbaScoreboardStrip />

      <div role="tablist" aria-label={t('תצוגה')} className="grid grid-cols-2 gap-1 rounded-2xl bg-slate-100 p-1 sm:max-w-sm">
        {(['players', 'teams'] as const).map((key) => (
          <button
            key={key}
            type="button"
            role="tab"
            aria-selected={view === key}
            onClick={() => setView(key)}
            className="min-h-11 rounded-xl text-sm font-semibold text-slate-600 transition aria-selected:bg-cyan-400/15 aria-selected:text-cyan-300 aria-selected:shadow-[inset_0_-2px_0_var(--color-cyan-400)]"
          >
            {key === 'players' ? t('שחקנים') : t('קבוצות')}
          </button>
        ))}
      </div>

      {twins.isPending ? <BallLoader label={t('מחשב דמיון…')} /> : null}
      {twins.isError ? <p className="text-red-700">{t('לא הצלחנו לטעון את הטבלה. נסו שוב בעוד רגע.')}</p> : null}
      {twins.data && !twins.data.nbaAvailable ? (
        <p role="status" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900 ring-1 ring-amber-200">
          {t('נתוני ה-NBA לא זמינים כרגע, לכן אין השוואה. הממוצעים שלכם מוצגים בכל זאת.')}
        </p>
      ) : null}

      {twins.data && view === 'players' ? (
        <section aria-label={t('שחקנים')} className="space-y-3">
          <div className="flex flex-wrap items-center gap-2 text-sm">
            <span className="text-slate-500">{t('מיון לפי')}</span>
            {SORTS.map((s) => (
              <button
                key={s.key}
                type="button"
                aria-pressed={sort === s.key}
                onClick={() => setSort(s.key)}
                className="min-h-9 rounded-full px-3 ltr:font-mono text-xs font-semibold text-slate-600 ring-1 ring-slate-200 transition aria-pressed:bg-brand-500/15 aria-pressed:text-brand-300 aria-pressed:ring-brand-500/50"
              >
                {s.label}
              </button>
            ))}
          </div>
          {twins.data.players.length === 0 ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין עדיין שחקנים בקבוצות שלך.')}</p>
          ) : (
            <ol className="space-y-2">
              {sortPlayers(twins.data.players, sort).map((player, index) => (
                <PlayerRow key={player.playerId} player={player} rank={index + 1} onOpen={() => setOpenPlayer(player)} />
              ))}
            </ol>
          )}
        </section>
      ) : null}

      {twins.data && view === 'teams' ? (
        <section aria-label={t('קבוצות')} className="grid gap-3 sm:grid-cols-2">
          {twins.data.teams.map((team, index) => (
            <TeamCard key={team.teamId} team={team} index={index} onOpen={() => setOpenTeam(team)} />
          ))}
        </section>
      ) : null}

      {openPlayer ? <PlayerTwinDialog player={openPlayer} onClose={() => setOpenPlayer(null)} /> : null}
      {openTeam ? <TeamTwinDialog team={openTeam} onClose={() => setOpenTeam(null)} /> : null}
    </div>
  )
}

function PlayerRow({ player, rank, onOpen }: { player: PlayerTwin; rank: number; onOpen: () => void }) {
  const best = player.matches[0]
  const a = player.averages
  const hasGames = a.games > 0
  return (
    <li className="animate-rise" style={{ animationDelay: `${Math.min(rank, 12) * 40}ms` }}>
      <button
        type="button"
        onClick={onOpen}
        disabled={!hasGames}
        className="group card grid w-full grid-cols-[auto_1fr_auto] items-center gap-3 rounded-2xl p-3 text-start ring-1 ring-slate-200 transition enabled:hover:-translate-y-0.5 enabled:hover:ring-cyan-400/50 disabled:opacity-60 sm:grid-cols-[2rem_auto_minmax(0,1fr)_repeat(4,3.5rem)_minmax(0,15rem)]"
      >
        <span className="hidden text-center font-mono text-sm font-bold text-slate-500 sm:block">{rank}</span>
        <PlayerBadge player={player} />
        <span className="min-w-0">
          <span className="block truncate font-bold">{player.fullName}</span>
          <span className="block truncate text-xs text-slate-500">
            {player.teams.map((team) => team.name).join(' · ')}
            {hasGames ? ` · ${t('{count} משחקים', { count: a.games })}` : ''}
          </span>
          {hasGames ? (
            <span className="mt-1 block truncate text-xs text-slate-600 tabular-nums sm:hidden">
              {t('{points} נק׳ · {rebounds} ריב׳ · {assists} אס׳', {
                points: formatAvg(a.points),
                rebounds: formatAvg(a.rebounds),
                assists: formatAvg(a.assists),
              })}
            </span>
          ) : null}
        </span>
        {(['points', 'rebounds', 'assists'] as const).map((key) => (
          <span key={key} className="hidden text-center sm:block">
            <span className="block font-mono text-[10px] text-slate-500">{STAT_LABELS[key].short}</span>
            <span className={`font-display font-black tabular-nums ${key === 'points' ? 'text-brand-300' : ''}`}>
              {hasGames ? formatAvg(a[key]) : '—'}
            </span>
          </span>
        ))}
        <span className="hidden text-center sm:block">
          <span className="block font-mono text-[10px] text-slate-500">{t('% מהשדה')}</span>
          <span className="font-display font-black tabular-nums">{hasGames ? formatPct(a.fieldGoalPct) : '—'}</span>
        </span>
        {best ? (
          <span className="flex min-w-0 items-center justify-end gap-2">
            <span className="hidden min-w-0 text-end sm:block">
              <span dir="ltr" className="block truncate text-sm font-semibold">
                {best.name}
              </span>
              <span dir="ltr" className="block text-xs text-slate-500">
                {best.teamAbbreviation}
              </span>
            </span>
            <NbaHeadshot nbaId={best.nbaId} name={best.name} className="size-11 transition group-hover:scale-110" />
            <SimilarityRing value={best.similarity} size="sm" />
          </span>
        ) : (
          <span className="text-end text-xs text-slate-500">{hasGames ? '—' : t('אין משחקים')}</span>
        )}
      </button>
    </li>
  )
}

function TeamCard({ team, index, onOpen }: { team: TeamTwin; index: number; onOpen: () => void }) {
  const best = team.matches[0]
  return (
    <button
      type="button"
      onClick={onOpen}
      className="group card animate-rise space-y-3 rounded-3xl p-4 text-start ring-1 ring-slate-200 transition hover:-translate-y-0.5 hover:ring-cyan-400/50"
      style={{ animationDelay: `${index * 80}ms` }}
    >
      <div className="flex items-center gap-3">
        <TeamAvatar
          team={{ id: team.teamId, name: team.name, color: team.color, imageUpdatedAt: team.imageUpdatedAt }}
          className="size-12"
        />
        <span className="min-w-0 flex-1">
          <span className="block truncate font-bold">{team.name}</span>
          <span className="block text-xs text-slate-500">
            {team.averages.games > 0
              ? t('{count} משחקים · {points} נק׳ למשחק', { count: team.averages.games, points: formatAvg(team.averages.points) })
              : t('אין משחקים')}
          </span>
        </span>
      </div>
      {best ? (
        <div className="flex items-center gap-3 rounded-2xl bg-slate-50 p-3 ring-1 ring-slate-200">
          <NbaLogo abbreviation={best.abbreviation} className="size-12 transition group-hover:scale-110 group-hover:rotate-6" />
          <span className="min-w-0 flex-1">
            <span className="block ltr:font-mono text-[10px] ltr:tracking-widest text-cyan-300 ltr:uppercase">{t('התאומה ב-NBA')}</span>
            <span dir="ltr" className="block truncate font-bold">
              {best.name}
            </span>
            {best.record ? (
              <span dir="ltr" className="block font-mono text-xs text-slate-500">
                {best.record}
              </span>
            ) : null}
          </span>
          <SimilarityRing value={best.similarity} size="sm" />
        </div>
      ) : null}
    </button>
  )
}

import { useState } from 'react'
import type { TeamGame } from '../models/stats'
import { STAT_LABELS, type CountKey } from '../utils/boxScore'
import { formatDayHeading } from '../utils/hallTime'
import { Button } from './Button'
import { t } from '../i18n'

interface GameLogProps {
  games: TeamGame[]
  canManage: boolean
  onDelete: (game: TeamGame) => void
}

const TABLE_COLUMNS: CountKey[] = ['minutes', 'points', 'rebounds', 'assists', 'steals', 'blocks', 'turnovers']

/** The team's games, newest first. Each card opens to the full box score. */
export function GameLog({ games, canManage, onDelete }: GameLogProps) {
  const [openId, setOpenId] = useState<string | null>(null)

  return (
    <ul className="space-y-2">
      {games.map((game, index) => {
        const result =
          game.opponentScore === null ? null : game.teamScore > game.opponentScore ? 'W' : game.teamScore < game.opponentScore ? 'L' : 'T'
        const top = game.lines[0]
        const isOpen = openId === game.id
        return (
          <li
            key={game.id}
            className="card overflow-hidden rounded-2xl ring-1 ring-slate-200 animate-rise"
            style={{ animationDelay: `${Math.min(index, 8) * 50}ms` }}
          >
            <button
              type="button"
              aria-expanded={isOpen}
              onClick={() => setOpenId(isOpen ? null : game.id)}
              className="flex w-full flex-wrap items-center gap-3 p-4 text-start transition hover:bg-slate-50"
            >
              <span
                className={`inline-flex size-10 shrink-0 items-center justify-center rounded-full font-display text-sm font-black ${
                  result === 'W'
                    ? 'bg-emerald-100 text-emerald-800'
                    : result === 'L'
                      ? 'bg-red-100 text-red-800'
                      : 'bg-slate-100 text-slate-600'
                }`}
                aria-label={result === 'W' ? t('ניצחון') : result === 'L' ? t('הפסד') : result === 'T' ? t('תיקו') : t('בלי תוצאה')}
              >
                {result === 'W' ? t('נ') : result === 'L' ? t('ה') : result === 'T' ? t('ת') : '·'}
              </span>
              <span className="min-w-0 flex-1">
                <span className="block font-bold">{game.opponent ? t('נגד {opponent}', { opponent: game.opponent }) : t('משחק')}</span>
                <span className="block text-xs text-slate-500">{formatDayHeading(game.playedOn)}</span>
              </span>
              <span dir="ltr" className="font-mono text-xl font-black tabular-nums">
                {game.teamScore}
                {game.opponentScore !== null ? <span className="text-slate-500"> – {game.opponentScore}</span> : null}
              </span>
              {top ? (
                <span className="w-full text-xs text-slate-500 sm:w-auto">
                  {t('הקלע המוביל: {name} ({points})', { name: top.playerName, points: top.stats.points })}
                </span>
              ) : null}
            </button>
            {isOpen ? (
              <div className="space-y-3 border-t border-slate-200 p-3 animate-pop">
                <div className="overflow-x-auto">
                  <table className="w-full min-w-[34rem] text-sm">
                    <caption className="sr-only">{t('טבלת סטטיסטיקה של המשחק')}</caption>
                    <thead>
                      <tr className="text-xs text-slate-500">
                        <th scope="col" className="p-2 text-start">
                          {t('שחקן')}
                        </th>
                        {TABLE_COLUMNS.map((key) => (
                          <th key={key} scope="col" className="p-2 font-mono">
                            <abbr title={STAT_LABELS[key].full} className="no-underline">
                              {STAT_LABELS[key].short}
                            </abbr>
                          </th>
                        ))}
                        <th scope="col" className="p-2 font-mono">
                          {t('מהשדה')}
                        </th>
                        <th scope="col" className="p-2 font-mono">
                          {t('שלשות')}
                        </th>
                        <th scope="col" className="p-2 font-mono">
                          {t('עונשין')}
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      {game.lines.map((line) => (
                        <tr key={line.playerId} className="border-t border-slate-200">
                          <th scope="row" className="p-2 text-start font-semibold">
                            {line.jerseyNumber !== null ? <span className="me-1 font-mono text-cyan-300">#{line.jerseyNumber}</span> : null}
                            {line.playerName}
                          </th>
                          {TABLE_COLUMNS.map((key) => (
                            <td
                              key={key}
                              className={`p-2 text-center font-mono tabular-nums ${key === 'points' ? 'font-bold text-brand-300' : ''}`}
                            >
                              {line.stats[key]}
                            </td>
                          ))}
                          <td
                            dir="ltr"
                            className="p-2 text-center font-mono tabular-nums"
                          >{`${line.stats.fieldGoalsMade}/${line.stats.fieldGoalsAttempted}`}</td>
                          <td
                            dir="ltr"
                            className="p-2 text-center font-mono tabular-nums"
                          >{`${line.stats.threePointersMade}/${line.stats.threePointersAttempted}`}</td>
                          <td
                            dir="ltr"
                            className="p-2 text-center font-mono tabular-nums"
                          >{`${line.stats.freeThrowsMade}/${line.stats.freeThrowsAttempted}`}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                {canManage ? (
                  <div className="flex justify-end">
                    <Button variant="ghost" className="text-red-700" onClick={() => onDelete(game)}>
                      {t('מחיקת המשחק')}
                    </Button>
                  </div>
                ) : null}
              </div>
            ) : null}
          </li>
        )
      })}
    </ul>
  )
}

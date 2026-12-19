import type { PlayerTwin, TeamTwin } from '../../models/stats'
import { playerComparison, similarityWord, teamComparison } from '../../utils/twins'
import { Modal } from '../Modal'
import { TeamAvatar } from '../TeamAvatar'
import { ComparisonBars } from './ComparisonBars'
import { NbaHeadshot, NbaLogo } from './NbaHeadshot'
import { PlayerBadge } from './PlayerBadge'
import { SimilarityRing } from './SimilarityRing'
import { StatTiles } from './StatTiles'
import { t } from '../../i18n'

/** Face-off: our player and the closest NBA player, the score, stat bars, and the runners-up. */
export function PlayerTwinDialog({ player, onClose }: { player: PlayerTwin; onClose: () => void }) {
  const best = player.matches[0]
  return (
    <Modal title={t('התאום של {name} ב-NBA', { name: player.fullName })} onClose={onClose}>
      {best ? (
        <div className="space-y-5">
          <div className="twin-faceoff grid grid-cols-[1fr_auto_1fr] items-center gap-2 text-center">
            <div className="twin-side-a space-y-1.5">
              <PlayerBadge player={player} className="mx-auto size-16 text-xl" />
              <p className="text-sm font-bold">{player.fullName}</p>
              <p className="text-xs text-slate-500">{t('{count} משחקים', { count: player.averages.games })}</p>
            </div>
            <div className="space-y-1">
              <SimilarityRing value={best.similarity} />
              <p className="text-[11px] font-semibold text-cyan-300">{similarityWord(best.similarity)}</p>
            </div>
            <div className="twin-side-b space-y-1.5">
              <NbaHeadshot nbaId={best.nbaId} name={best.name} className="mx-auto size-16" />
              <p dir="ltr" className="text-sm font-bold">
                {best.name}
              </p>
              <p dir="ltr" className="inline-flex items-center gap-1 text-xs text-slate-500">
                <NbaLogo abbreviation={best.teamAbbreviation} className="size-4" />
                {best.teamAbbreviation}
                {best.position ? ` · ${best.position}` : ''}
              </p>
            </div>
          </div>
          <div className="grid gap-3 sm:grid-cols-2">
            <StatTiles averages={player.averages} />
            <StatTiles averages={best.stats} tone="cyan" />
          </div>
          <div className="space-y-2">
            <h3 className="ltr:font-mono text-xs font-semibold ltr:tracking-widest text-slate-500 ltr:uppercase">{t('השוואה ל-36 דקות')}</h3>
            <ComparisonBars rows={playerComparison(player.averages, best.stats)} oursLabel={player.fullName} theirsLabel={best.name} />
          </div>
          {player.matches.length > 1 ? (
            <div className="space-y-2">
              <h3 className="ltr:font-mono text-xs font-semibold ltr:tracking-widest text-slate-500 ltr:uppercase">{t('דומים נוספים')}</h3>
              <ul className="grid gap-2 sm:grid-cols-2">
                {player.matches.slice(1).map((m) => (
                  <li key={m.nbaId} className="flex items-center gap-3 rounded-xl bg-slate-50 p-2 ring-1 ring-slate-200">
                    <NbaHeadshot nbaId={m.nbaId} name={m.name} className="size-10" />
                    <span className="min-w-0 flex-1">
                      <span dir="ltr" className="block truncate text-sm font-semibold">
                        {m.name}
                      </span>
                      <span dir="ltr" className="block text-xs text-slate-500">
                        {m.teamAbbreviation} · {m.stats.points.toFixed(1)} {t('נק׳')}
                      </span>
                    </span>
                    <SimilarityRing value={m.similarity} size="sm" />
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
          <p className="text-xs text-slate-500">
            {t('איך זה מחושב: כל נתון מומר ל-36 דקות ומושווה לפיזור של שחקני ה-NBA (ציון תקן).')}{' '}
            {t('נלקחים בחשבון גם אחוזי הקליעה וחלק השלשות מהזריקות. 100% = פרופיל זהה.')}
          </p>
        </div>
      ) : (
        <p className="text-sm text-slate-600">{t('אין עדיין מספיק נתונים להשוואה. רשמו משחק בעמוד הקבוצה.')}</p>
      )}
    </Modal>
  )
}

/** Our team against its closest NBA team, compared on ratios (assists per point, three-point share...) rather than volume. */
export function TeamTwinDialog({ team, onClose }: { team: TeamTwin; onClose: () => void }) {
  const best = team.matches[0]
  return (
    <Modal title={t('הקבוצה ב-NBA שהכי דומה ל{name}', { name: team.name })} onClose={onClose}>
      {best ? (
        <div className="space-y-5">
          <div className="twin-faceoff grid grid-cols-[1fr_auto_1fr] items-center gap-2 text-center">
            <div className="twin-side-a space-y-1.5">
              <TeamAvatar
                team={{ id: team.teamId, name: team.name, color: team.color, imageUpdatedAt: team.imageUpdatedAt }}
                className="mx-auto size-16"
              />
              <p className="text-sm font-bold">{team.name}</p>
            </div>
            <div className="space-y-1">
              <SimilarityRing value={best.similarity} />
              <p className="text-[11px] font-semibold text-cyan-300">{similarityWord(best.similarity)}</p>
            </div>
            <div className="twin-side-b space-y-1.5">
              <NbaLogo abbreviation={best.abbreviation} className="mx-auto size-16" />
              <p dir="ltr" className="text-sm font-bold">
                {best.name}
              </p>
              {best.record ? (
                <p dir="ltr" className="font-mono text-xs text-slate-500">
                  {best.record}
                </p>
              ) : null}
            </div>
          </div>
          <div className="space-y-2">
            <h3 className="ltr:font-mono text-xs font-semibold ltr:tracking-widest text-slate-500 ltr:uppercase">{t('ממוצע למשחק')}</h3>
            <ComparisonBars rows={teamComparison(team.averages, best.stats)} oursLabel={team.name} theirsLabel={best.name} />
          </div>
          {team.matches.length > 1 ? (
            <ul className="flex flex-wrap gap-2">
              {team.matches.slice(1).map((m) => (
                <li
                  key={m.abbreviation}
                  className="inline-flex items-center gap-2 rounded-full bg-slate-50 py-1 ps-1 pe-3 text-sm ring-1 ring-slate-200"
                >
                  <NbaLogo abbreviation={m.abbreviation} />
                  <span dir="ltr">{m.name}</span>
                  <span className="font-mono text-cyan-300">{m.similarity.toFixed(0)}%</span>
                </li>
              ))}
            </ul>
          ) : null}
          <p className="text-xs text-slate-500">
            {t('קבוצות מושוות לפי יחסים ולא לפי כמויות, למשל אסיסטים לנקודה וחלק השלשות מהזריקות,')} {t('כי משחק נוער קצר יותר ממשחק NBA.')}
          </p>
        </div>
      ) : (
        <p className="text-sm text-slate-600">{t('אין עדיין מספיק נתונים להשוואה. רשמו משחק בעמוד הקבוצה.')}</p>
      )}
    </Modal>
  )
}

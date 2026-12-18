import { useState } from 'react'
import type { RecordGameRequest, StatLine } from '../models/stats'
import type { RosterEntry } from '../models/team'
import { emptyLine, hasShots, lineProblem, STAT_LABELS, withDerivedPoints, type CountKey } from '../utils/boxScore'
import { todayInHall } from '../utils/hallTime'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { t } from '../i18n'

interface GameFormDialogProps {
  roster: RosterEntry[]
  isSaving: boolean
  error: unknown
  onSave: (request: RecordGameRequest) => void
  onClose: () => void
}

const COUNT_FIELDS: CountKey[] = ['minutes', 'points', 'rebounds', 'assists', 'steals', 'blocks', 'turnovers']
const SHOT_PAIRS: { made: CountKey; attempted: CountKey; label: string }[] = [
  { made: 'fieldGoalsMade', attempted: 'fieldGoalsAttempted', label: t('מהשדה (כולל שלשות)') },
  { made: 'threePointersMade', attempted: 'threePointersAttempted', label: t('שלשות') },
  { made: 'freeThrowsMade', attempted: 'freeThrowsAttempted', label: t('עונשין') },
]

/** Records one game: date, opponent, and a box score line for each player who played. Points follow the shots when shots are entered. */
export function GameFormDialog({ roster, isSaving, error, onSave, onClose }: GameFormDialogProps) {
  const [playedOn, setPlayedOn] = useState(todayInHall())
  const [opponent, setOpponent] = useState('')
  const [opponentScore, setOpponentScore] = useState('')
  const [lines, setLines] = useState<Record<string, StatLine>>({})
  const [submitted, setSubmitted] = useState(false)

  const played = roster.filter((p) => lines[p.playerId])
  const problems = played.map((p) => ({ player: p, problem: lineProblem(lines[p.playerId]!) })).filter((x) => x.problem)
  const dateProblem = playedOn > todayInHall() ? t('תאריך המשחק לא יכול להיות בעתיד.') : !playedOn ? t('נא לבחור תאריך.') : null
  const opponentScoreValue = opponentScore.trim() === '' ? null : Number(opponentScore)
  const scoreProblem =
    opponentScoreValue !== null && (!Number.isInteger(opponentScoreValue) || opponentScoreValue < 0 || opponentScoreValue > 300)
  const teamPoints = played.reduce((sum, p) => sum + (lines[p.playerId]?.points ?? 0), 0)

  const toggle = (playerId: string) =>
    setLines((current) => {
      const next = { ...current }
      if (next[playerId]) delete next[playerId]
      else next[playerId] = emptyLine(playerId)
      return next
    })

  const update = (playerId: string, key: CountKey, raw: string) =>
    setLines((current) => {
      const line = current[playerId]
      if (!line) return current
      const value = raw === '' ? 0 : Math.trunc(Number(raw))
      return { ...current, [playerId]: withDerivedPoints({ ...line, [key]: Number.isFinite(value) ? value : 0 }) }
    })

  const submit = (event: React.FormEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (played.length === 0 || problems.length > 0 || dateProblem || scoreProblem) return
    onSave({
      playedOn,
      opponent: opponent.trim() || null,
      teamScore: null,
      opponentScore: opponentScoreValue,
      lines: played.map((p) => lines[p.playerId]!),
    })
  }

  return (
    <Modal title={t('רישום משחק')} onClose={onClose}>
      <form noValidate onSubmit={submit} className="space-y-4">
        <FormAlert error={error} />
        <div className="grid grid-cols-2 gap-3">
          <FormField
            label={t('תאריך')}
            type="date"
            max={todayInHall()}
            value={playedOn}
            error={submitted ? (dateProblem ?? undefined) : undefined}
            onChange={(e) => setPlayedOn(e.target.value)}
          />
          <FormField
            label={t('נקודות היריבה')}
            type="number"
            inputMode="numeric"
            min={0}
            value={opponentScore}
            error={submitted && scoreProblem ? t('מספר שלם בין 0 ל-300.') : undefined}
            onChange={(e) => setOpponentScore(e.target.value)}
          />
        </div>
        <FormField
          label={t('יריבה')}
          placeholder={t('למשל: כוכבי השרון')}
          maxLength={60}
          value={opponent}
          onChange={(e) => setOpponent(e.target.value)}
        />

        <fieldset className="space-y-2">
          <legend className="mb-1 text-sm font-medium">{t('מי שיחק? סמנו שחקן ומלאו את השורה שלו')}</legend>
          {roster.length === 0 ? <p className="text-sm text-slate-500">{t('אין עדיין שחקנים בקבוצה.')}</p> : null}
          {roster.map((player) => {
            const line = lines[player.playerId]
            const problem = line ? lineProblem(line) : null
            return (
              <div
                key={player.playerId}
                className={`rounded-2xl ring-1 transition ${line ? 'bg-cyan-400/5 ring-cyan-400/40' : 'ring-slate-200'}`}
              >
                <label className="flex min-h-12 cursor-pointer items-center gap-3 px-3">
                  <input
                    type="checkbox"
                    className="size-5 accent-brand-500"
                    checked={Boolean(line)}
                    onChange={() => toggle(player.playerId)}
                  />
                  <span className="font-semibold">
                    {player.jerseyNumber !== null ? <span className="me-1 font-mono text-cyan-300">#{player.jerseyNumber}</span> : null}
                    {player.fullName}
                  </span>
                  {line ? (
                    <span className="ms-auto font-mono text-sm text-brand-300">{t('{count} נק׳', { count: line.points })}</span>
                  ) : null}
                </label>
                {line ? (
                  <div className="space-y-3 border-t border-slate-200 p-3 animate-pop">
                    <div className="grid grid-cols-4 gap-2 sm:grid-cols-7">
                      {COUNT_FIELDS.map((key) => (
                        <NumberCell
                          key={key}
                          label={STAT_LABELS[key].short}
                          fullLabel={`${STAT_LABELS[key].full} – ${player.fullName}`}
                          value={line[key]}
                          readOnly={key === 'points' && hasShots(line)}
                          onChange={(raw) => update(player.playerId, key, raw)}
                        />
                      ))}
                    </div>
                    <div className="grid grid-cols-3 gap-2">
                      {SHOT_PAIRS.map((pair) => (
                        <div key={pair.made} className="rounded-xl bg-slate-50 p-2">
                          <p className="mb-1 text-center text-[11px] font-semibold text-slate-500">{pair.label}</p>
                          <div className="flex items-center gap-1">
                            <NumberCell
                              compact
                              label={STAT_LABELS[pair.made].short}
                              fullLabel={`${STAT_LABELS[pair.made].full} – ${player.fullName}`}
                              value={line[pair.made]}
                              onChange={(raw) => update(player.playerId, pair.made, raw)}
                            />
                            <span aria-hidden="true" className="text-slate-400">
                              /
                            </span>
                            <NumberCell
                              compact
                              label={STAT_LABELS[pair.attempted].short}
                              fullLabel={`${STAT_LABELS[pair.attempted].full} – ${player.fullName}`}
                              value={line[pair.attempted]}
                              onChange={(raw) => update(player.playerId, pair.attempted, raw)}
                            />
                          </div>
                        </div>
                      ))}
                    </div>
                    {hasShots(line) ? <p className="text-xs text-slate-500">{t('הנקודות מחושבות לפי הקליעות.')}</p> : null}
                    {problem ? (
                      <p role="alert" className="text-sm text-red-700">
                        {problem}
                      </p>
                    ) : null}
                  </div>
                ) : null}
              </div>
            )
          })}
        </fieldset>

        {submitted && played.length === 0 ? (
          <p role="alert" className="text-sm text-red-700">
            {t('סמנו לפחות שחקן אחד ששיחק.')}
          </p>
        ) : null}

        <div className="flex flex-wrap items-center justify-end gap-2 pt-1">
          <p className="me-auto font-mono text-sm text-slate-600">
            {t('סה״כ לקבוצה: {points}', { points: teamPoints })}
            {opponentScoreValue !== null && !scoreProblem ? ` – ${opponentScoreValue}` : ''}
          </p>
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('שמירת המשחק')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}

interface NumberCellProps {
  label: string
  fullLabel: string
  value: number
  readOnly?: boolean
  compact?: boolean
  onChange: (raw: string) => void
}

function NumberCell({ label, fullLabel, value, readOnly = false, compact = false, onChange }: NumberCellProps) {
  return (
    <label className="block min-w-0 flex-1 text-center">
      {compact ? <span className="sr-only">{label}</span> : <span className="block text-[11px] font-semibold text-slate-500">{label}</span>}
      <input
        type="number"
        inputMode="numeric"
        min={0}
        aria-label={fullLabel}
        readOnly={readOnly}
        value={value}
        onFocus={(e) => e.currentTarget.select()}
        onChange={(e) => onChange(e.target.value)}
        className="mt-0.5 block w-full rounded-lg border border-slate-300 bg-white px-1 py-2 text-center font-mono text-base outline-none focus:border-cyan-400 focus:ring-2 focus:ring-cyan-400/20 read-only:border-transparent read-only:bg-transparent read-only:text-brand-300"
      />
    </label>
  )
}

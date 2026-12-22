import { useState } from 'react'
import { BallLoader } from './BallLoader'
import { FormAlert } from './FormAlert'
import { useRsvpReport } from '../hooks/useTeams'
import { todayInHall } from '../utils/hallTime'
import { attendanceRanges, formatGoingRate, goingRateBarWidth, type AttendanceRangeKey } from '../utils/attendanceReport'
import { RSVP_LABELS } from '../utils/teamLabels'
import { t } from '../i18n'

/**
 * The "נוכחות" tab of the team page (docs/api-contracts/attendance-report.md): who tends to come and who tends
 * not to answer, over a date range. Shown only to someone who can manage the team. The numbers are RSVP answers
 * given in advance, never recorded attendance - the app does not track who actually showed up.
 */
export function TeamAttendanceReport({ teamId }: { teamId: string }) {
  const ranges = attendanceRanges(todayInHall())
  const [rangeKey, setRangeKey] = useState<AttendanceRangeKey>('last30')
  const range = ranges.find((r) => r.key === rangeKey) ?? (ranges[0] as (typeof ranges)[number])
  const report = useRsvpReport(teamId, range.from, range.to)

  return (
    <div className="space-y-4">
      <p className="text-sm text-slate-600">
        {t('הנתונים הם תשובות שהשחקנים נתנו מראש לפני כל אירוע, ולא נוכחות בפועל - האפליקציה לא רושמת מי הגיע בסוף.')}
      </p>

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

      <FormAlert error={report.error} />
      {report.isPending ? <BallLoader label={t('טוען את הדוח…')} /> : null}

      {/* Announces the result of changing the date range, exactly once per change (the text only changes when the data does). */}
      <p role="status" className="sr-only">
        {report.isSuccess ? t('הדוח עודכן: {count} אירועים בטווח שנבחר.', { count: report.data.eventCount }) : ''}
      </p>

      {report.data ? (
        report.data.players.length === 0 ? (
          <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין עדיין שחקנים בקבוצה.')}</p>
        ) : report.data.eventCount === 0 ? (
          <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין אירועים בטווח הזה.')}</p>
        ) : (
          <div className="card overflow-x-auto rounded-2xl ring-1 ring-slate-200">
            <table className="w-full text-sm">
              <caption className="sr-only">{t('נוכחות השחקנים בטווח התאריכים שנבחר')}</caption>
              <thead className="text-xs text-slate-500">
                <tr>
                  <th scope="col" className="p-3 text-start font-medium">
                    {t('מס׳')}
                  </th>
                  <th scope="col" className="p-3 text-start font-medium">
                    {t('שם')}
                  </th>
                  <th scope="col" className="p-3 text-start font-medium">
                    {RSVP_LABELS.Going}
                  </th>
                  <th scope="col" className="p-3 text-start font-medium">
                    {RSVP_LABELS.NotGoing}
                  </th>
                  <th scope="col" className="p-3 text-start font-medium">
                    {RSVP_LABELS.Maybe}
                  </th>
                  <th scope="col" className="p-3 text-start font-medium">
                    {t('לא ענה')}
                  </th>
                  <th scope="col" className="p-3 text-start font-medium">
                    {t('אחוז אישורי הגעה')}
                  </th>
                </tr>
              </thead>
              <tbody>
                {report.data.players.map((player) => (
                  <tr key={player.playerId} className="border-t border-slate-100 align-top">
                    <td className="p-3 tabular-nums text-slate-500">{player.jerseyNumber ?? '–'}</td>
                    <th scope="row" className="p-3 text-start font-medium">
                      {player.fullName}
                    </th>
                    {player.hasAppAccount ? (
                      <>
                        <td className="p-3 tabular-nums">{player.going}</td>
                        <td className="p-3 tabular-nums">{player.notGoing}</td>
                        <td className="p-3 tabular-nums">{player.maybe}</td>
                        <td className="p-3 tabular-nums">{player.noAnswer}</td>
                        <td className="p-3">
                          <div className="flex items-center gap-2">
                            <span className="h-2 w-16 overflow-hidden rounded-full bg-slate-100" aria-hidden="true">
                              <span
                                className="block h-full rounded-full bg-brand-500"
                                style={{ width: `${goingRateBarWidth(player.goingRate)}%` }}
                              />
                            </span>
                            <span className="font-mono tabular-nums">{formatGoingRate(player.goingRate)}</span>
                          </div>
                        </td>
                      </>
                    ) : (
                      <td colSpan={5} className="p-3 text-slate-500">
                        {t('אין חשבון באפליקציה')}
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )
      ) : null}
    </div>
  )
}

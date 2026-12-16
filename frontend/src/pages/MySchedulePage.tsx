import { useState } from 'react'
import { EventCard } from '../components/EventCard'
import { useMyEvents, useRsvp } from '../hooks/useTeams'
import { todayInHall, utcRangeAround } from '../utils/hallTime'
import { BallLoader } from '../components/BallLoader'
import { Button } from '../components/Button'
import { useHallSettings } from '../hooks/useCourts'
import { buildIcs, downloadIcs, hallLocation } from '../utils/externalLinks'
import { t } from '../i18n'

/** "What's next for me": events of every team the player is on, with one-tap RSVP. */
export function MySchedulePage() {
  const { fromUtc, toUtc } = utcRangeAround(todayInHall(), 30)
  const events = useMyEvents(fromUtc, toUtc)
  const rsvp = useRsvp()
  const [now] = useState(() => Date.now())
  const { data: hall } = useHallSettings()
  const upcoming = events.data?.filter((e) => !e.isCancelled && Date.parse(e.endUtc) > now) ?? []

  const exportAll = () =>
    downloadIcs(
      'courtside-my-schedule.ics',
      buildIcs(
        upcoming.map((e) => ({
          id: e.id,
          title: `${e.title} · ${e.teamName}`,
          startUtc: e.startUtc,
          endUtc: e.endUtc,
          location: hallLocation(hall?.name, hall?.address, e.location),
        })),
        t('Courtside · הלו״ז שלי'),
      ),
    )

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-extrabold">{t('הלו״ז שלי')}</h1>
        {upcoming.length > 0 ? (
          <Button variant="secondary" className="min-h-9 py-1 text-sm" onClick={exportAll}>
            🗓️ {t('כל האירועים ליומן ({count})', { count: upcoming.length })}
          </Button>
        ) : null}
      </div>
      {events.isPending ? <BallLoader label={t('טוען…')} /> : null}
      {events.isError ? <p className="text-red-700">{t('לא הצלחנו לטעון את האירועים.')}</p> : null}
      {rsvp.isError ? (
        <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
          {t('לא הצלחנו לשמור את התשובה. ייתכן שהאירוע כבר התחיל או בוטל.')}
        </p>
      ) : null}
      {events.data?.length === 0 ? (
        <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין אירועים ב-30 הימים הקרובים.')}</p>
      ) : null}
      <ul className="space-y-2">
        {events.data?.map((event) => (
          <EventCard
            key={event.id}
            event={event}
            now={now}
            canManage={false}
            showTeam
            isAnswering={rsvp.isPending && rsvp.variables.eventId === event.id}
            onRsvp={(e, status) => rsvp.mutate({ eventId: e.id, status })}
          />
        ))}
      </ul>
    </div>
  )
}

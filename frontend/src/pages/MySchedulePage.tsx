import { useState } from 'react'
import { EventCard } from '../components/EventCard'
import { RsvpError } from '../components/RsvpError'
import { useRsvp } from '../hooks/useRsvp'
import { useMyEvents } from '../hooks/useTeams'
import { todayInHall, utcRangeAround } from '../utils/hallTime'
import { BallLoader } from '../components/BallLoader'
import { Button } from '../components/Button'
import { useHallSettings } from '../hooks/useCourts'
import { buildIcs, downloadIcs, hallLocation } from '../utils/externalLinks'
import { Icon } from '../components/Icon'
import { PageHeader } from '../components/PageHeader'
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
      <PageHeader
        title={t('הלו״ז שלי')}
        actions={
          upcoming.length > 0 ? (
            <Button variant="secondary" size="sm" onClick={exportAll}>
              <Icon name="schedule" className="size-4" />
              {t('כל האירועים ליומן ({count})', { count: upcoming.length })}
            </Button>
          ) : null
        }
      />
      {events.isPending ? <BallLoader label={t('טוען…')} /> : null}
      {events.isError ? <p className="text-red-700">{t('לא הצלחנו לטעון את האירועים.')}</p> : null}
      <RsvpError isShown={rsvp.isError} />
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
            onRsvp={(e, status) => rsvp.mutate({ eventId: e.id, status })}
          />
        ))}
      </ul>
    </div>
  )
}

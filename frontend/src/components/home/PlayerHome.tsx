import { useState } from 'react'
import { useRsvp } from '../../hooks/useRsvp'
import type { HomeSummary } from '../../models/home'
import { otherEventsAwaiting } from '../../utils/home'
import { EventCard } from '../EventCard'
import { RsvpError } from '../RsvpError'
import { HomeEmpty, HomeSection } from './HomeSection'
import { HomeTile, HomeTiles } from './HomeTile'
import { t } from '../../i18n'

/** Player: the next event with the answer buttons right there, then what else is waiting. */
export function PlayerHome({ home }: { home: HomeSummary }) {
  const [now] = useState(() => Date.now())
  const rsvp = useRsvp()
  const waiting = otherEventsAwaiting(home, now)

  return (
    <>
      <HomeSection title={t('האירוע הבא שלך')} link={{ to: '/schedule', label: t('ללו״ז המלא') }}>
        <RsvpError isShown={rsvp.isError} />
        {home.nextEvent ? (
          <ul>
            <EventCard
              event={home.nextEvent}
              now={now}
              canManage={false}
              showTeam
              onRsvp={(event, status) => rsvp.mutate({ eventId: event.id, status })}
            />
          </ul>
        ) : (
          <HomeEmpty text={t('אין אירועים ב-30 הימים הקרובים.')} action={{ to: '/calendar', label: t('ליומן האולם') }} />
        )}
      </HomeSection>
      <HomeTiles label={t('מה מחכה לך')}>
        <HomeTile
          to="/schedule"
          icon="schedule"
          value={waiting}
          label={t('אירועים נוספים שמחכים לתשובה')}
          hint={t('ב-7 הימים הקרובים')}
          needsAction={waiting > 0}
        />
        <HomeTile
          to="/inbox"
          icon="mail"
          value={home.unreadMessages}
          label={t('הודעות שלא נקראו')}
          needsAction={home.unreadMessages > 0}
        />
      </HomeTiles>
    </>
  )
}

import { useState } from 'react'
import type { HomeSummary } from '../../models/home'
import type { TeamEvent } from '../../models/team'
import { EventCard } from '../EventCard'
import { RsvpListDialog } from '../RsvpListDialog'
import { HomeEmpty, HomeSection } from './HomeSection'
import { HomeTile, HomeTiles } from './HomeTile'
import { TodayBookings } from './TodayBookings'
import { t } from '../../i18n'

/** Coach: today on the court, the next team event with who is coming, and the week in numbers. */
export function CoachHome({ home }: { home: HomeSummary }) {
  const [now] = useState(() => Date.now())
  const [openEvent, setOpenEvent] = useState<TeamEvent | null>(null)
  const { coach, nextEvent } = home

  return (
    <>
      {coach ? (
        <HomeTiles label={t('השבוע במספרים')}>
          <HomeTile to="/bookings" icon="bookings" value={coach.upcomingBookings} label={t('הזמנות השבוע')} hint={t('ב-7 הימים הקרובים')} />
          <HomeTile
            to="/teams"
            icon="schedule"
            value={coach.missingAnswers}
            label={t('תשובות הגעה חסרות')}
            hint={t('לאירועים ב-7 הימים הקרובים')}
            needsAction={coach.missingAnswers > 0}
          />
          <HomeTile to="/teams" icon="teams" value={coach.teamCount} label={t('הקבוצות שלי')} />
        </HomeTiles>
      ) : null}
      <TodayBookings bookings={home.todayBookings} />
      <HomeSection
        title={t('האירוע הבא')}
        {...(nextEvent ? { link: { to: `/teams/${nextEvent.teamId}`, label: t('לדף הקבוצה') } } : {})}
      >
        {nextEvent ? (
          <ul>
            <EventCard event={nextEvent} now={now} canManage showManageActions={false} showTeam onShowRsvps={setOpenEvent} />
          </ul>
        ) : (
          <HomeEmpty text={t('אין אירועים ב-30 הימים הקרובים.')} action={{ to: '/teams', label: t('לקבוצות שלי') }} />
        )}
      </HomeSection>
      {openEvent ? <RsvpListDialog event={openEvent} onClose={() => setOpenEvent(null)} /> : null}
    </>
  )
}

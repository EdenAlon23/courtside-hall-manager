import { useHomeSummary } from '../../hooks/useHome'
import type { User } from '../../models/auth'
import type { HomeSummary } from '../../models/home'
import { isEndpointMissing } from '../../services/apiClient'
import { formatDayHeading, todayInHall } from '../../utils/hallTime'
import { greetingName } from '../../utils/home'
import { BallLoader } from '../BallLoader'
import { BookCourtLink } from '../booking/BookCourtLink'
import { Button } from '../Button'
import { PageHeader } from '../PageHeader'
import { AdminHome } from './AdminHome'
import { CoachHome } from './CoachHome'
import { HomeShortcuts } from './HomeShortcuts'
import { NextBookings } from './NextBookings'
import { PlayerHome } from './PlayerHome'
import { t } from '../../i18n'

/**
 * The personal home page (docs/api-contracts/home-summary.md). The greeting and the shortcuts never depend on the request: a server
 * without the endpoint yet shows only them, and any other failure adds a message and a retry button.
 */
export function HomeDashboard({ user }: { user: User }) {
  const home = useHomeSummary(user.id)

  return (
    <div className="space-y-6">
      <PageHeader title={t('שלום, {name}', { name: greetingName(user.fullName) })} subtitle={formatDayHeading(home.data?.date ?? todayInHall())} />
      {user.role === 'Player' ? <BookCourtLink className="min-h-14 w-full text-lg sm:w-auto sm:px-10" /> : null}
      {home.data ? <RoleHome user={user} home={home.data} /> : null}
      {home.isPending ? <BallLoader label={t('טוען את היום שלך…')} /> : null}
      {home.isError && !home.data && !isEndpointMissing(home.error) ? (
        <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-red-50 p-4 text-sm text-red-800 ring-1 ring-red-200">
          <p>{t('לא הצלחנו לטעון את הנתונים של היום.')}</p>
          <Button variant="secondary" size="sm" isLoading={home.isFetching} onClick={() => void home.refetch()}>
            {t('ניסיון נוסף')}
          </Button>
        </div>
      ) : null}
      {user.role === 'Player' ? <NextBookings /> : null}
      <HomeShortcuts role={user.role} />
    </div>
  )
}

function RoleHome({ user, home }: { user: User; home: HomeSummary }) {
  switch (user.role) {
    case 'Player':
      return <PlayerHome home={home} />
    case 'Coach':
      return <CoachHome home={home} />
    case 'Admin':
      return <AdminHome home={home} />
  }
}

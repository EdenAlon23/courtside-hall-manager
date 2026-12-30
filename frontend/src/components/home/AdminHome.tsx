import type { HomeSummary } from '../../models/home'
import { formatShekels } from '../../utils/currency'
import { formatUtilizationCompact } from '../../utils/utilizationReport'
import { HomeTile, HomeTiles } from './HomeTile'
import { TodayBookings } from './TodayBookings'
import { t } from '../../i18n'

/** Admin: what waits for a decision, how full the hall is, and today's bookings by court. */
export function AdminHome({ home }: { home: HomeSummary }) {
  const { admin } = home
  return (
    <>
      {admin ? (
        <HomeTiles label={t('מצב האולם')}>
          <HomeTile
            to="/bookings"
            icon="bookings"
            value={admin.pendingApprovals}
            label={t('הזמנות שמחכות לאישור')}
            needsAction={admin.pendingApprovals > 0}
          />
          <HomeTile
            to="/admin/payments"
            icon="payments"
            value={formatShekels(admin.outstandingTotal)}
            label={t('חובות פתוחים')}
            hint={t('הזמנות שלא שולמו: {count}', { count: admin.outstandingCount })}
            needsAction={admin.outstandingCount > 0}
          />
          <HomeTile to="/admin/utilization" icon="utilization" value={formatUtilizationCompact(admin.todayUtilization)} label={t('ניצולת היום')} />
          <HomeTile
            to="/admin/utilization"
            icon="stats"
            value={formatUtilizationCompact(admin.weekUtilization)}
            label={t('ניצולת השבוע')}
            hint={t('היום ו-6 הימים הבאים')}
          />
        </HomeTiles>
      ) : null}
      <TodayBookings bookings={home.todayBookings} byCourt />
    </>
  )
}

import type { WeekAvailability } from '../models/booking'

/** How many hour slots across the whole week are fully `Free` (for the week view's screen-reader announcement). */
export function countFreeHours(week: WeekAvailability): number {
  return week.days.reduce((sum, day) => sum + day.hours.filter((hour) => hour.status === 'Free').length, 0)
}

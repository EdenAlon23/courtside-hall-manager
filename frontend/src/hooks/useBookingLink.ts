import { useEffect, useRef } from 'react'
import { useLocation, useNavigate, useSearchParams } from 'react-router'
import type { IsoDate } from '../models/booking'
import { hasBookingParams, readBookingLink, withoutBookingParams } from '../utils/bookingDraft'
import type { BookingFlow } from './useBookingFlow'
import { useAuth } from './useAuth'

/**
 * Opens the booking carried in the address (`/calendar?book=…`) and takes it out of the address, so a reload does not open it again.
 * A visitor signs in first and comes back to the same address. `isReady`: the court in the address has been checked.
 */
export function useBookingLink(flow: BookingFlow, { date, courtId, isReady }: { date: IsoDate; courtId: string | null; isReady: boolean }) {
  const { user, status } = useAuth()
  const navigate = useNavigate()
  const { pathname, search } = useLocation()
  const [params, setParams] = useSearchParams()
  /** The address already handled: the page can render again before the router has changed it. */
  const handled = useRef('')

  useEffect(() => {
    if (!hasBookingParams(params)) {
      handled.current = ''
      return
    }
    if (handled.current === search || status === 'loading' || !isReady) return
    handled.current = search
    const link = readBookingLink(params)
    if (link && !user) {
      void navigate('/login', { replace: true, state: { from: pathname + search } })
      return
    }
    setParams(withoutBookingParams(params), { replace: true })
    if (link) void flow.openLink(link, date, courtId)
  })
}

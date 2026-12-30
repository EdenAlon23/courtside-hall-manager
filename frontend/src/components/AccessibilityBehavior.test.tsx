import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useRef, useState } from 'react'
import { Link, MemoryRouter } from 'react-router'
import { usePageChange } from '../hooks/usePageChange'
import type { Booking, CourtArea } from '../models/booking'
import { BookingCard } from './BookingCard'
import { CourtAreaPicker } from './CourtAreaPicker'

function Page() {
  const mainRef = useRef<HTMLElement>(null)
  usePageChange(mainRef)
  return (
    <>
      <Link to="/teams">go</Link>
      <main ref={mainRef} tabIndex={-1} />
    </>
  )
}

describe('page changes', () => {
  it('sets the tab title, and moves focus to the content only after a navigation', async () => {
    render(
      <MemoryRouter initialEntries={['/calendar']}>
        <Page />
      </MemoryRouter>,
    )
    expect(document.title).toBe('יומן האולם · Courtside')
    expect(screen.getByRole('main')).not.toHaveFocus()

    await userEvent.click(screen.getByRole('link', { name: 'go' }))

    expect(document.title).toBe('קבוצות · Courtside')
    expect(screen.getByRole('main')).toHaveFocus()
  })
})

function Picker({ takenAreas = [] }: { takenAreas?: CourtArea[] }) {
  const [area, setArea] = useState<CourtArea>('Full')
  return <CourtAreaPicker value={area} onChange={setArea} allowsHalf takenAreas={takenAreas} />
}

describe('court area radio group', () => {
  afterEach(() => document.documentElement.removeAttribute('dir'))

  it('is one Tab stop and moves with the arrows in reading direction, skipping taken halves', async () => {
    document.documentElement.dir = 'rtl'
    render(<Picker takenAreas={['HalfA']} />)
    const [full, halfA, halfB] = screen.getAllByRole('radio')
    expect([full, halfA, halfB].map((r) => r?.tabIndex)).toEqual([0, -1, -1])

    full?.focus()
    await userEvent.keyboard('{ArrowLeft}')

    expect(halfB).toHaveFocus()
    expect(halfB).toBeChecked()
  })
})

const booking: Booking = {
  id: 'b1',
  courtId: 'c1',
  courtName: 'מגרש 1',
  area: 'Full',
  status: 'Cancelled',
  isLateCancellation: false,
  price: 200,
  paidAmount: 150,
  startLocal: '2027-01-12T20:00:00',
  endLocal: '2027-01-12T22:00:00',
  bookedByName: 'דנה',
} as Booking

const renderCard = (overrides: Partial<Booking>) =>
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { enabled: false } } })}>
      <BookingCard booking={{ ...booking, ...overrides }} isAdmin now={0} onMove={vi.fn()} onCancel={vi.fn()} onApprove={vi.fn()} onReject={vi.fn()} onPay={vi.fn()} />
    </QueryClientProvider>,
  )

describe('payments on a booking card', () => {
  it('still shows money that was collected before an in-time cancellation', () => {
    renderCard({})
    expect(screen.getByText(/שולם/)).toHaveTextContent('150')
    expect(screen.queryByRole('button', { name: 'רישום תשלום' })).not.toBeInTheDocument()
  })

  it('offers to record a payment only after approval', () => {
    renderCard({ status: 'Pending', paidAmount: 0, startUtc: '2027-01-12T18:00:00Z', endUtc: '2027-01-12T20:00:00Z' })
    expect(screen.queryByRole('button', { name: 'רישום תשלום' })).not.toBeInTheDocument()
  })
})

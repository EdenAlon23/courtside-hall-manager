import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { RsvpReport } from '../models/attendanceReport'
import { teamService } from '../services/teamService'
import { ApiError } from '../services/apiClient'
import { TeamAttendanceReport } from './TeamAttendanceReport'

vi.mock('../services/teamService', () => ({ teamService: { rsvpReport: vi.fn() } }))

const rsvpReport = vi.mocked(teamService.rsvpReport)

function renderReport() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <TeamAttendanceReport teamId="t1" />
    </QueryClientProvider>,
  )
}

const baseReport: RsvpReport = {
  teamId: 't1',
  from: '2027-02-09',
  to: '2027-03-10',
  eventCount: 8,
  players: [
    {
      playerId: 'p1',
      fullName: 'נועה כהן',
      jerseyNumber: 7,
      hasAppAccount: true,
      eventCount: 8,
      going: 5,
      notGoing: 1,
      maybe: 1,
      noAnswer: 1,
      goingRate: 0.625,
      answerRate: 0.875,
    },
    {
      playerId: 'p2',
      fullName: 'דן לוי',
      jerseyNumber: null,
      hasAppAccount: false,
      eventCount: 8,
      going: 0,
      notGoing: 0,
      maybe: 0,
      noAnswer: 8,
      goingRate: 0,
      answerRate: 0,
    },
  ],
}

describe('TeamAttendanceReport', () => {
  afterEach(() => vi.clearAllMocks())

  it('shows the explanatory line, a player’s RSVP counts and going rate', async () => {
    rsvpReport.mockResolvedValueOnce(baseReport)
    renderReport()

    expect(screen.getByText(/לא נוכחות בפועל/)).toBeInTheDocument()
    expect(await screen.findByText('נועה כהן')).toBeInTheDocument()
    expect(screen.getByText('62.5%')).toBeInTheDocument()
    expect(rsvpReport).toHaveBeenCalledWith('t1', expect.any(String), expect.any(String))
  })

  it('says a player without an app account cannot answer, instead of showing them as unresponsive', async () => {
    rsvpReport.mockResolvedValueOnce(baseReport)
    renderReport()

    expect(await screen.findByText('לשחקן אין חשבון באפליקציה, ולכן אינו יכול לענות על הזמנות')).toBeInTheDocument()
  })

  it('shows a message for a team without players', async () => {
    rsvpReport.mockResolvedValueOnce({ ...baseReport, eventCount: 0, players: [] })
    renderReport()

    expect(await screen.findByText('אין עדיין שחקנים בקבוצה.')).toBeInTheDocument()
  })

  it('shows a message for a range without events', async () => {
    rsvpReport.mockResolvedValueOnce({ ...baseReport, eventCount: 0 })
    renderReport()

    expect(await screen.findByText('אין אירועים בטווח הזה.')).toBeInTheDocument()
  })

  it('shows an error message when the report fails to load', async () => {
    rsvpReport.mockRejectedValueOnce(new ApiError(500, 'boom'))
    renderReport()

    expect(await screen.findByRole('alert')).toBeInTheDocument()
  })

  it('refetches with a wider range when the 90-day button is chosen', async () => {
    rsvpReport.mockResolvedValue(baseReport)
    renderReport()

    await screen.findByText('נועה כהן')
    expect(screen.getByRole('button', { name: '30 הימים האחרונים' })).toHaveAttribute('aria-pressed', 'true')

    await userEvent.click(screen.getByRole('button', { name: '90 הימים האחרונים' }))

    expect(screen.getByRole('button', { name: '90 הימים האחרונים' })).toHaveAttribute('aria-pressed', 'true')
    await waitFor(() => expect(rsvpReport).toHaveBeenCalledTimes(2))
    const [, firstFrom] = rsvpReport.mock.calls[0]!
    const [, secondFrom] = rsvpReport.mock.calls[1]!
    expect(secondFrom < firstFrom).toBe(true)
  })
})

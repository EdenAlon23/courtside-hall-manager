import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter, Route, Routes } from 'react-router'
import { AuthProvider } from '../context/AuthContext'
import type { TeamDetails } from '../models/team'
import { eventService, messageService, teamService } from '../services/teamService'
import { statsService } from '../services/statsService'
import { TeamPage } from './TeamPage'

vi.mock('../services/teamService', () => ({
  teamService: { get: vi.fn(), roster: vi.fn(), coaches: vi.fn() },
  eventService: { forTeam: vi.fn() },
  messageService: { list: vi.fn() },
}))
vi.mock('../services/statsService', () => ({ statsService: { games: vi.fn() } }))

const get = vi.mocked(teamService.get)
const roster = vi.mocked(teamService.roster)
const coaches = vi.mocked(teamService.coaches)
const forTeam = vi.mocked(eventService.forTeam)
const list = vi.mocked(messageService.list)
const games = vi.mocked(statsService.games)

const baseTeam: TeamDetails = {
  id: 't1',
  name: 'הפועל נוער',
  ageGroup: 'נוער',
  color: '#F97316',
  isActive: true,
  coachUserId: 'u1',
  coachName: 'דני כהן',
  playerCount: 0,
  canManage: false,
}

function renderTeamPage(team: TeamDetails) {
  get.mockResolvedValue(team)
  roster.mockResolvedValue([])
  coaches.mockResolvedValue([])
  forTeam.mockResolvedValue([])
  list.mockResolvedValue([])
  games.mockResolvedValue([])

  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <MemoryRouter initialEntries={['/teams/t1']}>
        <AuthProvider>
          <Routes>
            <Route path="/teams/:id" element={<TeamPage />} />
          </Routes>
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('TeamPage', () => {
  afterEach(() => {
    vi.clearAllMocks()
    window.localStorage.clear()
  })

  it('shows the roster-import button and the attendance tab to a coach who can manage the team', async () => {
    renderTeamPage({ ...baseTeam, canManage: true })

    expect(await screen.findByRole('button', { name: 'ייבוא מקובץ' })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'נוכחות' })).toBeInTheDocument()
  })

  it('hides the roster-import button and the attendance tab from a player who cannot manage the team', async () => {
    renderTeamPage({ ...baseTeam, canManage: false })

    expect(await screen.findByText('הפועל נוער')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'ייבוא מקובץ' })).not.toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: 'נוכחות' })).not.toBeInTheDocument()
  })
})

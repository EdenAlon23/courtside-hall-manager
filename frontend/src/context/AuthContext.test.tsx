import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useAuth } from '../hooks/useAuth'
import type { AuthResponse } from '../models/auth'
import { authService } from '../services/authService'
import { userWith } from '../test/fixtures'
import { AuthProvider } from './AuthContext'

vi.mock('../services/authService', () => ({ authService: { login: vi.fn(), logout: vi.fn(), refresh: vi.fn() } }))
const service = vi.mocked(authService)

const session = (id: string): AuthResponse => ({
  accessToken: `token-${id}`,
  accessTokenExpiresAt: '2099-01-01T00:00:00Z',
  user: { ...userWith('Coach'), id, fullName: id },
})

const loadPublic = vi.fn(() => Promise.resolve('public'))

function PublicPart() {
  return <p>{useQuery({ queryKey: ['hall'], queryFn: loadPublic, staleTime: Infinity }).data ?? 'loading'}</p>
}

function Probe() {
  const { user, login, logout } = useAuth()
  return (
    <>
      <output>{user?.fullName ?? 'nobody'}</output>
      <button type="button" onClick={() => void login({ email: 'a', password: 'b' })}>
        login
      </button>
      <button type="button" onClick={() => void logout()}>
        logout
      </button>
    </>
  )
}

async function signIn(id: string) {
  service.login.mockResolvedValueOnce(session(id))
  await userEvent.click(screen.getByRole('button', { name: 'login' }))
  await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent(id))
}

describe('cached data belongs to one person', () => {
  let client: QueryClient
  beforeEach(async () => {
    window.localStorage.clear()
    service.logout.mockResolvedValue(undefined)
    client = new QueryClient()
    render(
      <QueryClientProvider client={client}>
        <AuthProvider>
          <Probe />
          <PublicPart />
        </AuthProvider>
      </QueryClientProvider>,
    )
    await signIn('dana')
    client.setQueryData(['teams', 'roster', 't1'], ['050-000-0000'])
  })
  afterEach(() => {
    vi.clearAllMocks()
    window.localStorage.clear()
  })

  it('is gone after signing out, while what is on the screen loads again', async () => {
    await userEvent.click(screen.getByRole('button', { name: 'logout' }))
    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('nobody'))
    expect(client.getQueryData(['teams', 'roster', 't1'])).toBeUndefined()
    expect(await screen.findByText('public')).toBeInTheDocument()
    expect(loadPublic).toHaveBeenCalledTimes(2)
  })

  it('is gone when another account takes over the session', async () => {
    await signIn('noa')
    expect(client.getQueryData(['teams', 'roster', 't1'])).toBeUndefined()
  })

  it('stays when the same person gets a new token', async () => {
    await signIn('dana')
    expect(client.getQueryData(['teams', 'roster', 't1'])).toEqual(['050-000-0000'])
  })
})

import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { AuthProvider } from '../context/AuthContext'
import type { User } from '../models/auth'
import { LoginPage } from './LoginPage'
import { ProfilePage } from './ProfilePage'

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

const eden: User = { id: 'u1', fullName: 'עדן', email: 'eden@example.com', phone: null, role: 'Coach', isActive: true }
const session = (user: User) => ({ accessToken: 'token', accessTokenExpiresAt: '2030-01-01T00:00:00Z', user })

/** A signed-in browser: the silent refresh on mount returns the given user; other calls are answered by `handler`. */
function renderSignedIn(page: React.ReactNode, user: User, handler: (url: string, init?: RequestInit) => Response) {
  window.localStorage.setItem('cs_session_hint', '1')
  const fetchSpy = vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = String(input)
    return Promise.resolve(url.endsWith('/auth/refresh') ? json(session(user)) : handler(url, init))
  })
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <AuthProvider>{page}</AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return fetchSpy
}

describe('ProfilePage', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
  })

  it('saves the name and phone and shows the new values', async () => {
    const fetchSpy = renderSignedIn(<ProfilePage />, eden, (_url, init) =>
      json({ ...eden, ...JSON.parse(String(init?.body)), phone: '+972527654321' }),
    )

    const name = await screen.findByLabelText('שם מלא')
    await userEvent.clear(name)
    await userEvent.type(name, 'עדן אלון')
    await userEvent.type(screen.getByLabelText('טלפון'), '052-765-4321')
    await userEvent.click(screen.getByRole('button', { name: 'שמירה' }))

    expect(await screen.findByText('הפרטים נשמרו.')).toBeInTheDocument()
    const put = fetchSpy.mock.calls.find(([, init]) => init?.method === 'PUT')
    expect(String(put?.[0])).toMatch(/\/auth\/me$/)
    expect(JSON.parse(String(put?.[1]?.body))).toEqual({ fullName: 'עדן אלון', phone: '052-765-4321' })
  })

  it('shows a wrong current password next to that field', async () => {
    renderSignedIn(<ProfilePage />, eden, () =>
      json({ title: 'Validation', errors: { currentPassword: ['Current password is incorrect.'] } }, 400),
    )

    await userEvent.type(await screen.findByLabelText('סיסמה נוכחית'), 'not-my-password')
    await userEvent.type(screen.getByLabelText('סיסמה חדשה'), 'Brand-New-Pass-2026')
    await userEvent.type(screen.getByLabelText('אימות סיסמה חדשה'), 'Brand-New-Pass-2026')
    await userEvent.click(screen.getByRole('button', { name: 'עדכון סיסמה' }))

    expect(await screen.findByText('הסיסמה הנוכחית שגויה')).toBeInTheDocument()
  })

  it('locks the forms for a shared demo account', async () => {
    renderSignedIn(<ProfilePage />, { ...eden, email: 'coach@courtside.demo' }, () => json({}))

    expect(await screen.findByText(/חשבון דמו משותף/)).toBeInTheDocument()
    expect(screen.getByLabelText('שם מלא')).toBeDisabled()
  })
})

describe('LoginPage when already signed in', () => {
  afterEach(() => {
    vi.restoreAllMocks()
    window.localStorage.clear()
  })

  it('says who is signed in and lets them switch account', async () => {
    const fetchSpy = renderSignedIn(<LoginPage />, eden, () => new Response(null, { status: 204 }))

    expect(await screen.findByText('עדן')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'החלפת חשבון' }))

    await waitFor(() => expect(screen.queryByText('עדן')).not.toBeInTheDocument())
    expect(fetchSpy.mock.calls.some(([url]) => String(url).endsWith('/auth/logout'))).toBe(true)
  })
})

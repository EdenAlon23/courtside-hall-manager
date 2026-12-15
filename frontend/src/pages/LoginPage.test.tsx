import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import { AuthProvider } from '../context/AuthContext'
import { LoginPage } from './LoginPage'

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

function renderLogin() {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <AuthProvider>
          <LoginPage />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('LoginPage', () => {
  afterEach(() => vi.restoreAllMocks())

  it('shows validation errors without calling the API', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(json({ title: 'Session expired.' }, 401))
    renderLogin()

    await userEvent.click(screen.getByRole('button', { name: 'כניסה' }))

    expect(await screen.findByText('כתובת מייל לא תקינה')).toBeInTheDocument()
    // Only the silent refresh on mount, no login call.
    expect(fetchSpy.mock.calls.every(([url]) => String(url).endsWith('/auth/refresh'))).toBe(true)
  })

  it('shows a generic message on wrong credentials', async () => {
    vi.spyOn(globalThis, 'fetch').mockImplementation((input) =>
      Promise.resolve(json({ title: String(input).endsWith('/auth/login') ? 'Invalid credentials.' : 'Session expired.' }, 401)),
    )
    renderLogin()

    await userEvent.type(screen.getByLabelText('מייל'), 'coach@courtside.demo')
    await userEvent.type(screen.getByLabelText('סיסמה'), 'wrong-password')
    await userEvent.click(screen.getByRole('button', { name: 'כניסה' }))

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('המייל או הסיסמה שגויים'))
  })
})

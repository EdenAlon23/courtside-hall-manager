import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { UserRole } from '../models/auth'
import { homeService } from '../services/homeService'
import { TestProviders } from '../test/TestProviders'
import { authValue, makeHome, userWith } from '../test/fixtures'
import { AppShell } from './AppShell'

vi.mock('../services/homeService', () => ({ homeService: { summary: vi.fn() } }))
const summary = vi.mocked(homeService.summary)

function renderShell(role: UserRole | null, { path = '/calendar', unreadMessages = 0 } = {}) {
  summary.mockResolvedValue(makeHome({ unreadMessages }))
  const auth = authValue(role && userWith(role))
  render(
    <TestProviders auth={auth} path={path}>
      <AppShell>
        <h1>תוכן</h1>
      </AppShell>
    </TestProviders>,
  )
  return auth
}

// jsdom applies no CSS, so both the phone bar and the desktop header are present; each test looks inside one of them.
const bar = () => within(screen.getByRole('navigation', { name: 'ניווט תחתון' }))
const header = () => within(screen.getByRole('navigation', { name: 'ניווט ראשי' }))
const names = (elements: HTMLElement[]) => elements.map((element) => element.textContent)

afterEach(() => vi.resetAllMocks())

describe('phone bottom bar', () => {
  it.each([
    ['Coach', ['בית', 'יומן', 'הזמנות', 'קבוצות'], ['עוד']],
    ['Admin', ['בית', 'יומן', 'הזמנות', 'קבוצות'], ['עוד']],
    ['Player', ['בית', 'הלו״ז שלי', 'יומן', 'הודעות'], ['עוד']],
    [null, ['בית', 'יומן', 'האולם', 'מגרשים'], []],
  ] as const)('has at most five items for %s, starting with home', (role, links, buttons) => {
    renderShell(role)
    expect(names(bar().getAllByRole('link'))).toEqual(links)
    expect(names(bar().queryAllByRole('button'))).toEqual(buttons)
    expect(links.length + buttons.length).toBeLessThanOrEqual(5)
  })

  it('tells a player how many messages are unread, in words', async () => {
    renderShell('Player', { unreadMessages: 3 })
    expect(await bar().findByRole('link', { name: /^הודעות\s*\(3 הודעות שלא נקראו\)$/ })).toHaveAttribute('href', '/inbox')
  })

  it('asks for the unread count only for players, who have an inbox', () => {
    renderShell('Coach')
    expect(summary).not.toHaveBeenCalled()
  })
})

describe('"more" sheet', () => {
  it.each([
    ['Player', ['/bookings', '/hall', '/courts', '/stats', '/profile', '/privacy']],
    ['Coach', ['/hall', '/courts', '/stats', '/profile', '/privacy']],
    [
      'Admin',
      [
        '/hall',
        '/courts',
        '/stats',
        '/admin/payments',
        '/admin/utilization',
        '/admin/users',
        '/admin/audit',
        '/admin/settings',
        '/profile',
        '/privacy',
      ],
    ],
  ] as const)('gives %s every other page, the language and sign out', async (role, paths) => {
    const auth = renderShell(role)
    await userEvent.click(bar().getByRole('button', { name: 'עוד' }))

    const sheet = within(screen.getByRole('dialog', { name: 'עוד' }))
    expect(sheet.getAllByRole('link').map((link) => link.getAttribute('href'))).toEqual(paths)
    expect(sheet.getByRole('button', { name: /English/ })).toBeInTheDocument()
    await userEvent.click(sheet.getByRole('button', { name: 'יציאה' }))
    expect(auth.logout).toHaveBeenCalledOnce()
  })

  it('closes on navigation, and returns focus to its button when it is only closed', async () => {
    renderShell('Admin')
    const more = bar().getByRole('button', { name: 'עוד' })
    more.focus()
    await userEvent.keyboard('{Enter}')
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'סגירה' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(more).toHaveFocus()

    await userEvent.click(more)
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('link', { name: 'דוח ניצולת' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.getByRole('main')).toHaveFocus()
    expect(more).toHaveAttribute('aria-current', 'true')
  })
})

describe('desktop header', () => {
  it('keeps the admin links under one button, and home first', () => {
    renderShell('Admin')
    expect(names(header().getAllByRole('link'))).toEqual(['בית', 'יומן', 'האולם', 'הזמנות', 'קבוצות', 'סטטיסטיקה', 'מגרשים'])
    expect(header().getByRole('button', { name: 'ניהול' })).toHaveAttribute('aria-expanded', 'false')
  })

  it('has no admin button for a coach', () => {
    renderShell('Coach')
    expect(header().queryByRole('button', { name: 'ניהול' })).not.toBeInTheDocument()
  })

  it('opens with the keyboard, and Escape closes it and returns focus', async () => {
    renderShell('Admin')
    const button = header().getByRole('button', { name: 'ניהול' })
    button.focus()
    await userEvent.keyboard('{Enter}')
    expect(button).toHaveAttribute('aria-expanded', 'true')

    await userEvent.tab()
    expect(header().getByRole('link', { name: 'תשלומים' })).toHaveFocus()
    await userEvent.keyboard('{Escape}')

    expect(button).toHaveAttribute('aria-expanded', 'false')
    expect(button).toHaveFocus()
    expect(header().queryByRole('link', { name: 'תשלומים' })).not.toBeInTheDocument()
  })

  it('closes on an outside click and on navigation, and marks the current section', async () => {
    renderShell('Admin')
    const button = header().getByRole('button', { name: 'ניהול' })
    expect(button).not.toHaveAttribute('aria-current')
    await userEvent.click(button)
    await userEvent.click(screen.getByRole('heading', { name: 'תוכן' }))
    expect(button).toHaveAttribute('aria-expanded', 'false')

    await userEvent.click(button)
    await userEvent.click(header().getByRole('link', { name: 'יומן ביקורת' }))
    expect(button).toHaveAttribute('aria-expanded', 'false')
    expect(button).toHaveAttribute('aria-current', 'true')
  })
})

describe('page title of `/`', () => {
  it.each([
    ['Player', 'בית · Courtside'],
    [null, 'Courtside · ניהול אולם כדורסל'],
  ] as const)('for %s', (role, title) => {
    renderShell(role, { path: '/' })
    expect(document.title).toBe(title)
  })
})

import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { applyLang } from '../i18n'
import { ApiError } from '../services/apiClient'
import { userAdminService } from '../services/userAdminService'
import type { User } from '../models/auth'
import type { AdminUser, AdminUserPage, PlayerCandidate } from '../models/userAdmin'
import { UserAdminPage } from './UserAdminPage'

// docs/api-contracts/user-administration.md: the screen's rules (role visibility, disconnect-on-role-change,
// confirmation text, the optional `isSharedDemo`/`player` fields, and the demo-admin message).

vi.mock('../services/userAdminService', () => ({
  userAdminService: {
    list: vi.fn(),
    setRole: vi.fn(),
    setActive: vi.fn(),
    playerCandidates: vi.fn(),
    connectPlayer: vi.fn(),
    disconnectPlayer: vi.fn(),
  },
}))

const { authUserRef } = vi.hoisted(() => ({ authUserRef: { current: null as User | null } }))
vi.mock('../hooks/useAuth', () => ({ useAuth: () => ({ user: authUserRef.current }) }))

const list = vi.mocked(userAdminService.list)
const setRole = vi.mocked(userAdminService.setRole)
const setActive = vi.mocked(userAdminService.setActive)
const playerCandidates = vi.mocked(userAdminService.playerCandidates)
const connectPlayer = vi.mocked(userAdminService.connectPlayer)
const disconnectPlayer = vi.mocked(userAdminService.disconnectPlayer)

const admin: User = { id: 'admin-1', fullName: 'מנהל האולם', email: 'admin@example.com', phone: null, role: 'Admin', isActive: true }

const ownRow: AdminUser = { id: 'admin-1', fullName: 'מנהל האולם', email: 'admin@example.com', phone: null, role: 'Admin', isActive: true }
const demoRow: AdminUser = {
  id: 'demo-1',
  fullName: 'מנהל דמו',
  email: 'admin@courtside.demo',
  phone: null,
  role: 'Admin',
  isActive: true,
  isSharedDemo: true,
}
const connectedPlayerRow: AdminUser = {
  id: 'u-player',
  fullName: 'דנה כהן',
  email: 'dana@example.com',
  phone: '+972501234567',
  role: 'Player',
  isActive: true,
  isSharedDemo: false,
  player: { playerId: 'p1', fullName: 'דנה הכרטיס', teamNames: ['הפועל נוער'] },
}
const unconnectedPlayerRow: AdminUser = {
  id: 'u-player2',
  fullName: 'עדן לוי',
  email: 'eden@example.com',
  phone: null,
  role: 'Player',
  isActive: true,
  isSharedDemo: false,
  player: null,
}
const activeCoachRow: AdminUser = {
  id: 'u-coach',
  fullName: 'יוסי כהן',
  email: 'yossi@example.com',
  phone: null,
  role: 'Coach',
  isActive: true,
  isSharedDemo: false,
}
/** A Latin-named fixture for the English-mode test, so the "no leaked Hebrew" check isn't tripped up by real user data. */
const englishCoachRow: AdminUser = {
  id: 'u-coach-en',
  fullName: 'Yossi Cohen',
  email: 'yossi@example.com',
  phone: null,
  role: 'Coach',
  isActive: true,
  isSharedDemo: false,
}
/** An older server's response: no `isSharedDemo`, no `player` at all (not even `null`). */
const legacyRow = {
  id: 'u-legacy',
  fullName: 'משתמש ישן',
  email: 'legacy@example.com',
  phone: null,
  role: 'Player',
  isActive: true,
} as AdminUser

function page(items: AdminUser[], overrides: Partial<AdminUserPage> = {}): AdminUserPage {
  return { items, page: 1, pageSize: 20, totalCount: items.length, ...overrides }
}

function renderPage() {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <UserAdminPage />
    </QueryClientProvider>,
  )
}

describe('UserAdminPage', () => {
  beforeEach(() => {
    authUserRef.current = admin
  })
  afterEach(() => {
    vi.clearAllMocks()
    applyLang('he')
  })

  it('shows no role/status actions for the admin\'s own row or a shared demo account, each with a short reason', async () => {
    list.mockResolvedValue(page([ownRow, demoRow, activeCoachRow]))
    renderPage()

    const ownTr = (await screen.findByText('מנהל האולם')).closest('tr') as HTMLElement
    expect(within(ownTr).getByText('זה החשבון שלך')).toBeInTheDocument()
    expect(within(ownTr).queryByRole('combobox')).not.toBeInTheDocument()
    expect(within(ownTr).queryByRole('button')).not.toBeInTheDocument()

    const demoTr = screen.getByText('מנהל דמו').closest('tr') as HTMLElement
    expect(within(demoTr).getByText('חשבון דמו משותף')).toBeInTheDocument()
    expect(within(demoTr).queryByRole('combobox')).not.toBeInTheDocument()

    const coachTr = screen.getByText('יוסי כהן').closest('tr') as HTMLElement
    expect(within(coachTr).getByRole('combobox')).toBeInTheDocument()
    expect(within(coachTr).getByRole('button', { name: 'השבתה' })).toBeInTheDocument()
  })

  it('changing the role select alone does not open the confirmation (WCAG 3.2.2: no context change from input)', async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([connectedPlayerRow]))
    renderPage()

    const row = (await screen.findByText('דנה כהן')).closest('tr') as HTMLElement
    const updateButton = within(row).getByRole('button', { name: 'עדכון תפקיד' })
    expect(updateButton).toBeDisabled()

    await user.selectOptions(within(row).getByRole('combobox'), 'Coach')

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(updateButton).toBeEnabled()
  })

  it('warns that leaving the Player role disconnects the player card, and only disconnects after confirmation', async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([connectedPlayerRow]))
    setRole.mockResolvedValue({ ...connectedPlayerRow, role: 'Coach', player: null })
    renderPage()

    const row = (await screen.findByText('דנה כהן')).closest('tr') as HTMLElement
    await user.selectOptions(within(row).getByRole('combobox'), 'Coach')
    await user.click(within(row).getByRole('button', { name: 'עדכון תפקיד' }))

    expect(await screen.findByRole('dialog')).toBeInTheDocument()
    expect(screen.getByText('החיבור לכרטיס השחקן יתנתק גם הוא.', { exact: false })).toBeInTheDocument()
    expect(setRole).not.toHaveBeenCalled()

    await user.click(screen.getByRole('button', { name: 'אישור השינוי' }))
    expect(setRole).toHaveBeenCalledWith('u-player', 'Coach')
  })

  it('does not warn about disconnecting when the role change does not leave Player, or there is no card connected', async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([unconnectedPlayerRow]))
    setRole.mockResolvedValue({ ...unconnectedPlayerRow, role: 'Coach' })
    renderPage()

    const row = (await screen.findByText('עדן לוי')).closest('tr') as HTMLElement
    await user.selectOptions(within(row).getByRole('combobox'), 'Coach')
    await user.click(within(row).getByRole('button', { name: 'עדכון תפקיד' }))

    expect(await screen.findByRole('dialog')).toBeInTheDocument()
    expect(screen.queryByText('החיבור לכרטיס השחקן יתנתק גם הוא.', { exact: false })).not.toBeInTheDocument()
  })

  it('explains what happens before deactivating, and calls the API only after confirmation', async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([activeCoachRow]))
    setActive.mockResolvedValue({ ...activeCoachRow, isActive: false })
    renderPage()

    await user.click(await screen.findByRole('button', { name: 'השבתה' }))

    const dialog = screen.getByRole('dialog')
    expect(within(dialog).getByText('השבתת משתמש')).toBeInTheDocument()
    expect(within(dialog).getByText(/לא יוכל\/תוכל להתחבר מחדש/)).toBeInTheDocument()
    expect(setActive).not.toHaveBeenCalled()

    await user.click(within(dialog).getByRole('button', { name: 'השבתה' }))
    expect(setActive).toHaveBeenCalledWith('u-coach', false)
  })

  it('lists player candidates, marks a matching phone in text, and connects on request', async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([unconnectedPlayerRow]))
    const candidates: PlayerCandidate[] = [
      { playerId: 'p10', fullName: 'עדן לוי', phoneMasked: '+97250***1234', teamNames: ['נוער א'], phoneMatches: true },
      { playerId: 'p11', fullName: 'עדן אחר', phoneMasked: '+97252***9999', teamNames: [], phoneMatches: false },
    ]
    playerCandidates.mockResolvedValue(candidates)
    connectPlayer.mockResolvedValue({ ...unconnectedPlayerRow, player: { playerId: 'p10', fullName: 'עדן לוי', teamNames: ['נוער א'] } })
    renderPage()

    await user.click(await screen.findByRole('button', { name: 'חיבור לכרטיס שחקן' }))
    expect(await screen.findByText('עדן אחר')).toBeInTheDocument()
    const matchedRow = screen.getByText('עדן לוי', { selector: 'p.font-semibold' }).closest('li') as HTMLElement
    expect(within(matchedRow).getByText('הטלפון תואם לחשבון')).toBeInTheDocument()
    const otherRow = screen.getByText('עדן אחר').closest('li') as HTMLElement
    expect(within(otherRow).queryByText('הטלפון תואם לחשבון')).not.toBeInTheDocument()

    await user.click(within(matchedRow).getByRole('button', { name: 'חיבור' }))
    expect(connectPlayer).toHaveBeenCalledWith('u-player2', 'p10')
  })

  it('asks for confirmation before disconnecting a connected player', async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([connectedPlayerRow]))
    disconnectPlayer.mockResolvedValue(undefined)
    renderPage()

    await user.click(await screen.findByRole('button', { name: 'ניתוק' }))
    const dialog = screen.getByRole('dialog')
    expect(within(dialog).getByText('ניתוק מכרטיס שחקן')).toBeInTheDocument()
    expect(within(dialog).getByText('החשבון לא יראה עוד את לוח הזמנים וההודעות של הקבוצה.')).toBeInTheDocument()
    expect(disconnectPlayer).not.toHaveBeenCalled()

    await user.click(within(dialog).getByRole('button', { name: 'ניתוק' }))
    expect(disconnectPlayer).toHaveBeenCalledWith('u-player')
  })

  it('treats a missing isSharedDemo/player (an older server) as absent, without crashing', async () => {
    list.mockResolvedValue(page([legacyRow]))
    renderPage()

    expect(await screen.findByText('משתמש ישן')).toBeInTheDocument()
    const row = screen.getByText('משתמש ישן').closest('tr') as HTMLElement
    expect(within(row).getByRole('combobox')).toBeInTheDocument() // not treated as a protected/demo row
    expect(within(row).getByRole('button', { name: 'חיבור לכרטיס שחקן' })).toBeInTheDocument() // no `player` => not connected
  })

  it('shows a "coming soon" message, not a crash, when the server does not have the endpoint yet', async () => {
    list.mockRejectedValue(new ApiError(404, 'Not Found'))
    renderPage()

    expect(await screen.findByText(/בקרוב/)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('shows a generic error for any other failure', async () => {
    list.mockRejectedValue(new ApiError(500, 'Server error'))
    renderPage()

    expect(await screen.findByRole('alert')).toBeInTheDocument()
  })

  it('shows an empty state when there are no matching users', async () => {
    list.mockResolvedValue(page([]))
    renderPage()

    expect(await screen.findByText('לא נמצאו משתמשים.')).toBeInTheDocument()
  })

  it('tells the shared demo admin the screen is closed, and does not try to load the list', async () => {
    authUserRef.current = { ...admin, email: 'admin@courtside.demo' }
    renderPage()

    expect(await screen.findByText(/סגור בחשבון הדמו המשותף/)).toBeInTheDocument()
    expect(list).not.toHaveBeenCalled()
  })

  it('pages: "הבא" loads and shows page 2, using totalCount to know there is one', async () => {
    const user = userEvent.setup()
    list.mockImplementation((_search: string, pageArg: number) =>
      Promise.resolve(
        pageArg === 2 ? page([activeCoachRow], { page: 2, totalCount: 25 }) : page([connectedPlayerRow], { page: 1, totalCount: 25 }),
      ),
    )
    renderPage()

    expect(await screen.findByText('דנה כהן')).toBeInTheDocument()
    expect(screen.getByText('עמוד 1 מתוך 2')).toBeInTheDocument()
    const nextButton = screen.getByRole('button', { name: 'הבא' })
    expect(nextButton).toBeEnabled()
    expect(screen.getByRole('button', { name: 'הקודם' })).toBeDisabled()

    await user.click(nextButton)

    expect(await screen.findByText('יוסי כהן')).toBeInTheDocument()
    expect(screen.queryByText('דנה כהן')).not.toBeInTheDocument()
    expect(screen.getByText('עמוד 2 מתוך 2')).toBeInTheDocument()
    expect(list).toHaveBeenLastCalledWith('', 2)
  })

  it("shows the API's own 409 message for a connect conflict, not the generic one", async () => {
    const user = userEvent.setup()
    list.mockResolvedValue(page([unconnectedPlayerRow]))
    playerCandidates.mockResolvedValue([
      { playerId: 'p10', fullName: 'עדן לוי', phoneMasked: '+97250***1234', teamNames: [], phoneMatches: true },
    ])
    connectPlayer.mockRejectedValue(new ApiError(409, 'הכרטיס כבר מחובר לחשבון אחר.', undefined, {}, { title: 'הכרטיס כבר מחובר לחשבון אחר.' }))
    renderPage()

    await user.click(await screen.findByRole('button', { name: 'חיבור לכרטיס שחקן' }))
    await user.click(await screen.findByRole('button', { name: 'חיבור' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('הכרטיס כבר מחובר לחשבון אחר.')
    expect(screen.queryByText('כבר קיים פריט עם הפרטים האלה.')).not.toBeInTheDocument()
  })

  it('reactivates an inactive user and reflects the new status once confirmed', async () => {
    const user = userEvent.setup()
    const inactiveCoach: AdminUser = { ...activeCoachRow, isActive: false }
    list.mockResolvedValueOnce(page([inactiveCoach])).mockResolvedValue(page([{ ...inactiveCoach, isActive: true }]))
    setActive.mockResolvedValue({ ...inactiveCoach, isActive: true })
    renderPage()

    expect(await screen.findByText('לא פעיל')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'הפעלה' }))

    const dialog = screen.getByRole('dialog')
    expect(within(dialog).getByText('הפעלת משתמש')).toBeInTheDocument()
    expect(within(dialog).getByText('המשתמש/ת יוכל/תוכל להתחבר שוב.')).toBeInTheDocument()

    await user.click(within(dialog).getByRole('button', { name: 'הפעלה' }))
    expect(setActive).toHaveBeenCalledWith('u-coach', true)

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(await screen.findByText('פעיל')).toBeInTheDocument()
    expect(screen.queryByText('לא פעיל')).not.toBeInTheDocument()
  })

  it('shows a card per user (not the table) below the sm breakpoint, with actions directly visible', async () => {
    const matchMediaSpy = vi.spyOn(window, 'matchMedia').mockImplementation(
      (query: string) =>
        ({
          matches: query === '(max-width: 639px)',
          media: query,
          onchange: null,
          addListener: vi.fn(),
          removeListener: vi.fn(),
          addEventListener: vi.fn(),
          removeEventListener: vi.fn(),
          dispatchEvent: vi.fn(),
        }) as unknown as MediaQueryList,
    )
    list.mockResolvedValue(page([activeCoachRow]))
    renderPage()

    expect(await screen.findByText('יוסי כהן')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    const card = screen.getByText('יוסי כהן').closest('li') as HTMLElement
    expect(within(card).getByText('yossi@example.com')).toBeInTheDocument()
    expect(within(card).getByRole('combobox')).toBeInTheDocument()
    expect(within(card).getByRole('button', { name: 'השבתה' })).toBeInTheDocument()

    matchMediaSpy.mockRestore()
  })

  it('shows only English chrome in English mode, with no leaked Hebrew', async () => {
    applyLang('en')
    list.mockResolvedValue(page([englishCoachRow]))
    renderPage()

    expect(await screen.findByRole('heading', { name: 'User administration' })).toBeInTheDocument()
    expect(await screen.findByText('Yossi Cohen')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Deactivate' })).toBeInTheDocument()
    const HEBREW = /[֐-׿]/
    expect(HEBREW.test(document.body.textContent ?? '')).toBe(false)
  })
})

import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import type { TeamDetails } from '../models/team'
import { TeamAvatar } from './TeamAvatar'
import { TeamImagePicker } from './TeamImagePicker'

const team: TeamDetails = {
  id: 't1',
  name: 'הפועל נוער (דמו)',
  ageGroup: 'U18',
  color: '#F97316',
  isActive: true,
  coachUserId: 'c1',
  coachName: 'מאיה',
  playerCount: 8,
  canManage: true,
  imageUpdatedAt: null,
}

const wrap = (node: ReactNode) => render(<QueryClientProvider client={new QueryClient()}>{node}</QueryClientProvider>)

describe('TeamAvatar', () => {
  it('shows the team color with initials when there is no image, without fetching', () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    const { container } = wrap(<TeamAvatar team={team} />)

    expect(container).toHaveTextContent('הנ')
    expect(fetchSpy).not.toHaveBeenCalled()
  })
})

describe('TeamImagePicker', () => {
  afterEach(() => vi.restoreAllMocks())

  it('refuses a file that is not PNG, JPEG or WebP before uploading', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify(team), { status: 200 }))
    const { container } = wrap(<TeamImagePicker team={team} />)

    const input = container.querySelector<HTMLInputElement>('input[type=file]')!
    await userEvent.upload(input, new File(['<svg/>'], 'logo.svg', { type: 'image/svg+xml' }), { applyAccept: false })

    expect(await screen.findByRole('alert')).toHaveTextContent('PNG, JPEG או WebP')
    expect(fetchSpy.mock.calls.some(([, init]) => init?.method === 'PUT')).toBe(false)
  })
})

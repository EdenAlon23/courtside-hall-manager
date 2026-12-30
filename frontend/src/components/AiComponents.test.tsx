import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ReactNode } from 'react'
import type { BookingProposal } from '../models/ai'
import { AiBookingBox } from './AiBookingBox'
import { MessageComposerDialog } from './MessageComposerDialog'

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

const quota = { used: 1, limit: 30, isLiveModel: false }

function renderWithQuery(ui: ReactNode) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  return render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>)
}

/** Routes the fake server by path so the quota query and the action can answer differently. */
function fakeApi(action: (url: string, init?: RequestInit) => Response) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = String(input)
    return Promise.resolve(url.endsWith('/ai/quota') ? json(quota) : action(url, init))
  })
}

const proposal: BookingProposal = {
  isComplete: true,
  clarificationQuestion: null,
  courtId: 'c2',
  teamId: 't1',
  date: '2027-01-12',
  startTime: '20:00',
  durationMinutes: 120,
  confidence: 0.9,
  preview: {
    courtId: 'c2',
    courtName: 'מגרש 2',
    area: 'Full',
    teamId: 't1',
    teamName: 'הפועל נוער (דמו)',
    startLocal: '2027-01-12T20:00:00',
    endLocal: '2027-01-12T22:00:00',
    durationMinutes: 120,
    price: 440,
    initialStatus: 'Confirmed',
    isAvailable: true,
    alternatives: [],
  },
  issues: [],
  quota,
}

describe('AiBookingBox', () => {
  it('shows the checked proposal and hands a prefilled draft to the normal form', async () => {
    fakeApi(() => json(proposal))
    const onUse = vi.fn()
    renderWithQuery(<AiBookingBox onUseProposal={onUse} />)

    await userEvent.type(screen.getByLabelText('תארו את ההזמנה במילים'), 'מגרש 2 ביום שלישי ב-20:00 לשעתיים')
    await userEvent.click(screen.getByRole('button', { name: 'הצע הזמנה' }))
    await userEvent.click(await screen.findByRole('button', { name: 'המשך לאישור' }))

    expect(screen.getByText(/440/)).toBeInTheDocument()
    expect(onUse).toHaveBeenCalledWith({
      courtId: 'c2',
      date: '2027-01-12',
      startTime: '20:00',
      durationMinutes: 120,
      teamId: 't1',
      area: 'Full',
    })
  })

  it('asks the follow-up question when details are missing', async () => {
    fakeApi(() => json({ ...proposal, isComplete: false, preview: null, clarificationQuestion: 'באיזה מגרש?' }))
    renderWithQuery(<AiBookingBox onUseProposal={vi.fn()} />)

    await userEvent.type(screen.getByLabelText('תארו את ההזמנה במילים'), 'מחר ב-20:00')
    await userEvent.click(screen.getByRole('button', { name: 'הצע הזמנה' }))

    expect(await screen.findByText('באיזה מגרש?')).toBeInTheDocument()
  })

  it('falls back to the normal form when the quota is used up', async () => {
    fakeApi(() => json({ title: 'quota' }, 429))
    renderWithQuery(<AiBookingBox onUseProposal={vi.fn()} />)

    await userEvent.type(screen.getByLabelText('תארו את ההזמנה במילים'), 'מגרש 1 מחר ב-20:00')
    await userEvent.click(screen.getByRole('button', { name: 'הצע הזמנה' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('נגמרה המכסה היומית')
  })
})

describe('MessageComposerDialog AI draft', () => {
  it('puts the draft into the editable fields and marks the message as AI-assisted', async () => {
    fakeApi(() => json({ subject: 'עדכון אימון', body: 'היי, האימון ביום חמישי עובר ל-21:00.', quota }))
    const onSend = vi.fn()
    renderWithQuery(
      <MessageComposerDialog
        teamId="t1"
        teamName="הפועל נוער"
        roster={[]}
        draft={null}
        isSending={false}
        error={null}
        onSend={onSend}
        onClose={vi.fn()}
      />,
    )

    await userEvent.click(screen.getByText('נסח עם AI'))
    await userEvent.type(screen.getByLabelText('מה רוצים להגיד?'), 'האימון ביום חמישי עובר ל-21:00')
    await userEvent.click(screen.getByRole('button', { name: 'נסח' }))
    expect(await screen.findByDisplayValue('היי, האימון ביום חמישי עובר ל-21:00.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'שליחה' }))

    expect(onSend).toHaveBeenCalledWith(expect.objectContaining({ subject: 'עדכון אימון', isAiAssisted: true }))
  })
})

describe('AiBookingBox on a phone', () => {
  it('opens and closes with one button and keeps what was typed', async () => {
    fakeApi(() => json(proposal))
    renderWithQuery(<AiBookingBox onUseProposal={vi.fn()} />)
    await userEvent.click(screen.getByRole('button', { name: 'הרחבה: הזמנה בשפה חופשית' }))
    await userEvent.type(screen.getByLabelText('תארו את ההזמנה במילים'), 'מחר ב-20:00')

    const close = screen.getByRole('button', { name: 'צמצום: הזמנה בשפה חופשית' })
    expect(close).toHaveAttribute('aria-expanded', 'true')
    await userEvent.click(close)

    expect(close).toHaveAttribute('aria-expanded', 'false')
    expect(screen.getByLabelText('תארו את ההזמנה במילים')).toHaveValue('מחר ב-20:00')
  })
})

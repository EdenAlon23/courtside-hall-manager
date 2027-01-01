import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import type { RosterEntry } from '../models/team'
import { ApiError } from '../services/apiClient'
import { PlayerFormDialog } from './PlayerFormDialog'

const player: RosterEntry = {
  playerId: 'p1',
  fullName: 'שחקן בדיקה',
  phoneE164: '+972501234567',
  email: null,
  jerseyNumber: 7,
  role: 'Player',
  consentMessaging: false,
  consentGivenBy: null,
  hasAppAccount: false,
  guardianName: null,
  guardianPhoneE164: null,
  birthDate: null,
  otherTeams: [],
}

function renderForm(entry: RosterEntry, error: unknown = null) {
  const onUpdate = vi.fn()
  render(
    <MemoryRouter>
      <PlayerFormDialog player={entry} isSaving={false} error={error} onAdd={vi.fn()} onUpdate={onUpdate} onClose={vi.fn()} />
    </MemoryRouter>,
  )
  return onUpdate
}

describe('PlayerFormDialog', () => {
  it("shows the server's own words when it refuses the change with 403", () => {
    const title = 'חשבון הדמו לא יכול לשנות פרטים של שחקנים שאחרים הוסיפו.'
    renderForm(player, new ApiError(403, title, undefined, {}, { title }))
    expect(screen.getByRole('alert')).toHaveTextContent(title)
  })

  it('saves a player whose number is known', async () => {
    const onUpdate = renderForm(player)
    await userEvent.click(screen.getByRole('button', { name: 'שמירה' }))
    expect(onUpdate).toHaveBeenCalledWith(expect.objectContaining({ phone: '050-123-4567' }), { jerseyNumber: 7, role: 'Player' })
  })

  it('never sends a masked number back to the server', async () => {
    const onUpdate = renderForm({ ...player, phoneE164: '+97250***4567', contactHidden: true })
    await userEvent.click(screen.getByRole('button', { name: 'שמירה' }))
    expect(await screen.findByLabelText('טלפון נייד')).toBeInvalid()
    expect(onUpdate).not.toHaveBeenCalled()
  })
})

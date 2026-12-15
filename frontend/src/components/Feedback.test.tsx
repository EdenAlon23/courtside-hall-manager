import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { BallLoader } from './BallLoader'
import { SuccessNotice } from './SuccessNotice'

describe('feedback components', () => {
  it('announces loading with its label; the ball is decoration only', () => {
    render(<BallLoader label="טוען זמינות…" />)

    expect(screen.getByRole('status')).toHaveTextContent('טוען זמינות…')
    expect(screen.getByRole('status').querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
  })

  it('announces a confirmed booking and can be dismissed', async () => {
    const onClose = vi.fn()
    render(<SuccessNotice message="ההזמנה נקלטה" onClose={onClose} />)

    expect(screen.getByRole('status')).toHaveTextContent('ההזמנה נקלטה')
    await userEvent.click(screen.getByRole('button', { name: 'סגירה' }))
    expect(onClose).toHaveBeenCalled()
  })
})

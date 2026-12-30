import type { FormEvent } from 'react'
import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Button } from './Button'

describe('Button while loading', () => {
  it('keeps focus and ignores clicks and form submits', async () => {
    const onClick = vi.fn()
    const onSubmit = vi.fn((event: FormEvent) => event.preventDefault())
    const form = (isLoading: boolean) => (
      <form onSubmit={onSubmit}>
        <input aria-label="שדה" />
        <Button type="submit" isLoading={isLoading} onClick={onClick}>
          שמירה
        </Button>
      </form>
    )
    const { rerender } = render(form(false))
    const button = screen.getByRole('button', { name: 'שמירה' })
    await userEvent.click(button)
    expect([onClick, onSubmit].map((fn) => fn.mock.calls.length)).toEqual([1, 1])

    rerender(form(true))
    expect(button).toHaveFocus()
    expect(button).toHaveAttribute('aria-disabled', 'true')
    await userEvent.keyboard('{Enter}')
    fireEvent.click(button)
    await userEvent.type(screen.getByLabelText('שדה'), 'א{Enter}')
    expect([onClick, onSubmit].map((fn) => fn.mock.calls.length)).toEqual([1, 1])
  })

  it('is natively disabled only by the disabled prop', () => {
    render(<Button disabled>שמירה</Button>)
    expect(screen.getByRole('button')).toBeDisabled()
  })
})

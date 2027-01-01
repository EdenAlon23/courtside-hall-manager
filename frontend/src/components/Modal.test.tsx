import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StrictMode, useState } from 'react'
import { Modal } from './Modal'

// The dialog is unmounted (not `.close()`d) when a "Cancel"/"Close" button calls `onClose`, so the browser's own
// focus-restoration (which only runs for a real `.close()`, e.g. Esc) never fires; Modal must do it itself.

function Harness({ fallbackGone = false }: { fallbackGone?: boolean }) {
  const [open, setOpen] = useState(false)
  return (
    <div>
      <h1>כותרת הדף</h1>
      {!fallbackGone ? (
        <button type="button" onClick={() => setOpen(true)}>
          פתיחה
        </button>
      ) : null}
      {open ? (
        <Modal title="כותרת" onClose={() => setOpen(false)}>
          <button type="button" onClick={() => setOpen(false)}>
            סגירה
          </button>
        </Modal>
      ) : null}
    </div>
  )
}

describe('Modal focus restoration', () => {
  it('returns focus to the control that opened it when closed via a button (not Escape)', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    const openButton = screen.getByRole('button', { name: 'פתיחה' })
    await user.click(openButton)
    expect(screen.getByRole('dialog')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'סגירה' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(openButton).toHaveFocus()
  })

  it('closes the dialog before returning focus, as the page is inert until then, and calls onClose only once', async () => {
    const onClose = vi.fn()
    const order: string[] = []
    const close = vi.spyOn(HTMLDialogElement.prototype, 'close').mockImplementation(function (this: HTMLDialogElement) {
      order.push('close')
      this.removeAttribute('open')
      this.dispatchEvent(new Event('close'))
    })
    const opener = document.createElement('button')
    document.body.append(opener)
    opener.focus()
    const { unmount } = render(
      <Modal title="כותרת" onClose={onClose}>
        תוכן
      </Modal>,
    )
    opener.blur()
    opener.addEventListener('focus', () => order.push('focus'))
    unmount()
    expect(order).toEqual(['close', 'focus'])
    expect(onClose).not.toHaveBeenCalled()
    close.mockRestore()
    opener.remove()
  })

  it('stays open through the double mount of development mode', async () => {
    const onClose = vi.fn()
    render(
      <StrictMode>
        <Modal title="כותרת" onClose={onClose}>
          תוכן
        </Modal>
      </StrictMode>,
    )
    await new Promise((resolve) => setTimeout(resolve, 20))
    expect(onClose).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('falls back to the page heading when the opener no longer exists in the DOM', async () => {
    function HarnessWithRemoval() {
      const [open, setOpen] = useState(true)
      const [openerGone, setOpenerGone] = useState(false)
      return (
        <div>
          <h1>כותרת הדף</h1>
          {!openerGone ? (
            <button type="button" onClick={() => setOpen(true)}>
              פתיחה
            </button>
          ) : null}
          {open ? (
            <Modal
              title="כותרת"
              onClose={() => {
                setOpenerGone(true)
                setOpen(false)
              }}
            >
              <button
                type="button"
                onClick={() => {
                  setOpenerGone(true)
                  setOpen(false)
                }}
              >
                סגירה
              </button>
            </Modal>
          ) : null}
        </div>
      )
    }
    const user = userEvent.setup()
    render(<HarnessWithRemoval />)

    await user.click(screen.getByRole('button', { name: 'סגירה' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'פתיחה' })).not.toBeInTheDocument()
    expect(screen.getByText('כותרת הדף')).toHaveFocus()
  })

  it('falls back to the page heading when the opener disappears in the same render that closes the dialog', async () => {
    function HarnessWithSuccess() {
      const [state, setState] = useState<'idle' | 'open' | 'done'>('idle')
      return (
        <div>
          <h1>כותרת הדף</h1>
          {state === 'open' ? (
            <Modal title="כותרת" onClose={() => setState('idle')}>
              <button type="button" onClick={() => setState('done')}>
                אישור
              </button>
            </Modal>
          ) : null}
          {state !== 'done' ? (
            <button type="button" onClick={() => setState('open')}>
              ניתוק
            </button>
          ) : null}
        </div>
      )
    }
    const user = userEvent.setup()
    render(<HarnessWithSuccess />)

    await user.click(screen.getByRole('button', { name: 'ניתוק' }))
    await user.click(screen.getByRole('button', { name: 'אישור' }))
    expect(screen.queryByRole('button', { name: 'ניתוק' })).not.toBeInTheDocument()
    expect(screen.getByText('כותרת הדף')).toHaveFocus()
  })
})

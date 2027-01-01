import { useLayoutEffect, useRef, type ReactNode } from 'react'

interface ModalProps {
  title: string
  /** `sheet` sits at the bottom edge of the screen, near the thumb. */
  variant?: 'dialog' | 'sheet'
  onClose: () => void
  children: ReactNode
}

/**
 * Moves focus back to whatever opened the dialog (a native `showModal()` would do this itself when closed via
 * `.close()`, e.g. Esc - but every "Cancel"/"Close" button here calls the `onClose` prop directly, which unmounts
 * the dialog without ever calling `.close()`, so the browser never gets the chance). If the opener is gone from the
 * DOM, land on the page's own heading, or failing that its <main>, so focus is never simply dropped to <body>.
 */
function restoreFocusOnClose(opener: HTMLElement | null): void {
  if (opener && document.contains(opener)) {
    opener.focus()
    // The same render that closes the dialog can also remove the opener (e.g. "Disconnect" disappears once it worked),
    // which drops focus to <body>. Check again once that render is done.
    queueMicrotask(() => {
      if (document.activeElement === document.body) focusPageHeading()
    })
    return
  }
  focusPageHeading()
}

function focusPageHeading(): void {
  const fallback = document.querySelector<HTMLElement>('h1') ?? document.querySelector<HTMLElement>('main')
  if (!fallback) return
  if (!fallback.hasAttribute('tabindex')) fallback.setAttribute('tabindex', '-1')
  fallback.focus()
}

const VARIANTS = {
  dialog: 'm-auto max-h-[calc(100dvh-2rem)] w-[min(34rem,calc(100%-2rem))] rounded-2xl',
  sheet: 'mx-auto mt-auto mb-0 max-h-[calc(100dvh-4rem)] w-full max-w-lg rounded-t-3xl pb-[env(safe-area-inset-bottom)]',
} as const

/**
 * Shared native <dialog> wrapper: focus trap, Esc-to-close and backdrop come from the browser.
 * Esc fires onClose; a "Cancel" button calls onClose directly and the parent unmounts the dialog.
 */
export function Modal({ title, variant = 'dialog', onClose, children }: ModalProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const openerRef = useRef<HTMLElement | null>(null)
  const titleId = `modal-${title.replace(/\s+/g, '-')}`

  /** Closing below also fires `close`, which must not reach `onClose` a second time. */
  const isCleaningUp = useRef(false)

  useLayoutEffect(() => {
    const dialog = dialogRef.current
    isCleaningUp.current = false
    // `document.body` is not a real opener (nothing was focused when the dialog appeared); treat it as none.
    const active = document.activeElement
    openerRef.current = active instanceof HTMLElement && active !== document.body ? active : null
    dialog?.showModal()
    return () => {
      // Until the dialog is closed the rest of the page is inert, and nothing in it can take focus.
      isCleaningUp.current = true
      dialog?.close()
      restoreFocusOnClose(openerRef.current)
    }
  }, [])

  return (
    <dialog
      ref={dialogRef}
      onClose={() => {
        // `close` arrives later; by then a development re-mount may have opened the dialog again.
        if (!isCleaningUp.current && !dialogRef.current?.open) onClose()
      }}
      aria-labelledby={titleId}
      className={`overflow-y-auto has-[[data-dialog-footer]]:scroll-pb-40 bg-white p-0 text-ink shadow-xl ring-1 ring-slate-200 backdrop:bg-night/70 backdrop:backdrop-blur-sm animate-pop ${VARIANTS[variant]}`}
    >
      <div className="space-y-4 p-5">
        <h2 id={titleId} className="text-lg font-bold">
          {title}
        </h2>
        {children}
      </div>
    </dialog>
  )
}

/**
 * The last row of a long dialog, always on the screen: in place at the end, and stuck to the bottom edge before that.
 * The dialog's scroll padding (above) keeps a focused field from ending up behind it.
 */
export function DialogFooter({ children }: { children: ReactNode }) {
  return (
    <div data-dialog-footer className="sticky bottom-0 z-10 -mx-5 -mb-5 flex flex-wrap items-center gap-2 border-t border-slate-200 bg-white px-5 py-3">
      {children}
    </div>
  )
}

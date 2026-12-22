import type { KeyboardEvent } from 'react'

/**
 * Arrow-key movement inside a tablist or radiogroup (WAI-ARIA pattern): moves focus to the next enabled item and
 * selects it. Left and right follow the reading direction, so in Hebrew the left arrow goes forward.
 */
export function moveWithArrows(event: KeyboardEvent<HTMLElement>): void {
  const isRtl = document.documentElement.dir === 'rtl'
  const forward = event.key === 'ArrowDown' || event.key === (isRtl ? 'ArrowLeft' : 'ArrowRight')
  const backward = event.key === 'ArrowUp' || event.key === (isRtl ? 'ArrowRight' : 'ArrowLeft')
  if (!forward && !backward) return

  const items = [...event.currentTarget.querySelectorAll<HTMLButtonElement>('[role="tab"], [role="radio"]')].filter((item) => !item.disabled)
  const current = items.indexOf(event.target as HTMLButtonElement)
  if (current < 0) return
  event.preventDefault()
  const next = items[(current + (forward ? 1 : -1) + items.length) % items.length]
  next?.focus()
  next?.click()
}

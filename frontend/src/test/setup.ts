import '@testing-library/jest-dom/vitest'

// jsdom does not implement <dialog> modality yet; a minimal stand-in is enough to render dialog content in tests.
if (typeof HTMLDialogElement !== 'undefined' && !HTMLDialogElement.prototype.showModal) {
  HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
    this.setAttribute('open', '')
  }
  HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
    this.removeAttribute('open')
    this.dispatchEvent(new Event('close'))
  }
}

// jsdom does not lay out the page, so it has no `Element.scrollIntoView` at all; a no-op stand-in lets components
// that scroll a container into view (e.g. to today's column) run in tests without throwing.
if (typeof HTMLElement !== 'undefined' && !HTMLElement.prototype.scrollIntoView) {
  HTMLElement.prototype.scrollIntoView = function scrollIntoView() {
    // no-op: there is no real layout/scrolling to perform in jsdom
  }
}

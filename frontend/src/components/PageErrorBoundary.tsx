import { Component, type ReactNode } from 'react'
import { useLocation } from 'react-router'
import { PageHeader } from './PageHeader'
import { t } from '../i18n'

interface BoundaryProps {
  /** A new value (the visitor moved to another address) clears the error and renders the page again. */
  resetKey: string
  children: ReactNode
}

interface BoundaryState {
  hasError: boolean
  resetKey: string
}

class Boundary extends Component<BoundaryProps, BoundaryState> {
  override state = { hasError: false, resetKey: this.props.resetKey }

  static getDerivedStateFromError() {
    return { hasError: true }
  }

  /** Not a React `key`: that would remount healthy pages, and lose their state, whenever the query string changes. */
  static getDerivedStateFromProps({ resetKey }: BoundaryProps, state: BoundaryState): BoundaryState | null {
    return resetKey === state.resetKey ? null : { hasError: false, resetKey }
  }

  override render() {
    if (!this.state.hasError) return this.props.children
    return (
      <div role="alert" className="space-y-4 text-center">
        <PageHeader className="justify-center" title={t('משהו השתבש בדף הזה')} />
        {/* A full page load on purpose: it also clears whatever state led to the error. */}
        <a href="/" className="text-brand-600 underline">
          {t('חזרה לדף הבית')}
        </a>
      </div>
    )
  }
}

/** Without a boundary React removes the whole app when one page throws; with it the header and navigation stay usable. */
export function PageErrorBoundary({ children }: { children: ReactNode }) {
  const { pathname, search } = useLocation()
  return <Boundary resetKey={pathname + search}>{children}</Boundary>
}

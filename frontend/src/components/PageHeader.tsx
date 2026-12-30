import type { ReactNode } from 'react'

interface PageHeaderProps {
  title: ReactNode
  subtitle?: ReactNode
  /** Buttons or links on the far side of the title; they wrap below it on a narrow screen. */
  actions?: ReactNode
  className?: string
}

/** The one page heading: every page's h1 has the same size and weight. */
export function PageHeader({ title, subtitle, actions, className = '' }: PageHeaderProps) {
  return (
    <header className={`flex flex-wrap items-center justify-between gap-x-4 gap-y-3 ${className}`}>
      <div className="min-w-0 space-y-1">
        <h1 className="text-2xl font-black break-words text-slate-900 sm:text-3xl">{title}</h1>
        {subtitle ? <p className="text-sm text-slate-600">{subtitle}</p> : null}
      </div>
      {actions ? <div className="flex flex-wrap items-center gap-2">{actions}</div> : null}
    </header>
  )
}

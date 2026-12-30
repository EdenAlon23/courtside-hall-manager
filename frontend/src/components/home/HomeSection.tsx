import { useId, type ReactNode } from 'react'
import { Link } from 'react-router'

interface HomeSectionProps {
  title: string
  link?: { to: string; label: string }
  children: ReactNode
}

export function HomeSection({ title, link, children }: HomeSectionProps) {
  const id = useId()
  return (
    <section aria-labelledby={id} className="space-y-2">
      <div className="flex items-center justify-between gap-3">
        <h2 id={id} className="text-lg font-bold">
          {title}
        </h2>
        {link ? (
          <Link to={link.to} className="inline-flex min-h-8 items-center text-sm font-semibold text-brand-700 hover:underline">
            {link.label}
          </Link>
        ) : null}
      </div>
      {children}
    </section>
  )
}

/** A quiet "nothing here" with the next useful step. */
export function HomeEmpty({ text, action }: { text: string; action: { to: string; label: string } }) {
  return (
    <div className="card flex flex-wrap items-center justify-between gap-3 rounded-2xl p-4 ring-1 ring-slate-200">
      <p className="text-sm text-slate-600">{text}</p>
      <Link
        to={action.to}
        className="inline-flex min-h-10 items-center rounded-xl px-4 text-sm font-semibold text-brand-700 ring-1 ring-brand-500/40 hover:bg-brand-50"
      >
        {action.label}
      </Link>
    </div>
  )
}

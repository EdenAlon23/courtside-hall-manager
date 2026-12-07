import type { ReactNode } from 'react'

interface AppShellProps {
  children: ReactNode
}

/** Mobile-first layout: compact header now; bottom navigation is added with the first feature screens. */
export function AppShell({ children }: AppShellProps) {
  return (
    <div className="flex min-h-dvh flex-col">
      <header className="bg-ink text-white">
        <div className="mx-auto flex max-w-5xl items-center gap-3 px-4 py-3">
          <img src="/favicon.svg" alt="" className="size-8" />
          <span className="text-lg font-extrabold tracking-tight">Courtside</span>
        </div>
      </header>
      <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-8">{children}</main>
      <footer className="px-4 py-6 text-center text-xs text-slate-500">
        פרויקט גמר · קורס LLM ·{' '}
        <a className="underline hover:text-brand-600" href="https://github.com/EdenAlon23/courtside-hall-manager">
          קוד מקור ב-GitHub
        </a>
      </footer>
    </div>
  )
}

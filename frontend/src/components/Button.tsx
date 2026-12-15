import type { ButtonHTMLAttributes } from 'react'

type Variant = 'primary' | 'secondary' | 'danger' | 'ghost'

const VARIANTS: Record<Variant, string> = {
  primary:
    'bg-brand-600 bg-[linear-gradient(180deg,rgb(255_255_255/0.14),transparent)] text-snow shadow-glow hover:bg-brand-500 disabled:bg-brand-600/50 disabled:shadow-none',
  secondary: 'bg-white text-ink ring-1 ring-slate-300 hover:bg-slate-50 hover:ring-brand-500/60',
  danger: 'bg-red-600 text-snow hover:bg-red-500',
  ghost: 'text-slate-700 hover:bg-slate-100',
}

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant
  isLoading?: boolean
}

export function Button({ variant = 'primary', isLoading = false, className = '', children, disabled, ...props }: ButtonProps) {
  return (
    <button
      type="button"
      disabled={disabled || isLoading}
      aria-busy={isLoading || undefined}
      className={`inline-flex min-h-11 items-center justify-center gap-2 rounded-xl px-4 py-2 font-semibold transition enabled:active:scale-[0.97] disabled:cursor-not-allowed ${VARIANTS[variant]} ${className}`}
      {...props}
    >
      {isLoading ? (
        <span className="size-4 animate-spin rounded-full border-2 border-current border-t-transparent" aria-hidden="true" />
      ) : null}
      {children}
    </button>
  )
}

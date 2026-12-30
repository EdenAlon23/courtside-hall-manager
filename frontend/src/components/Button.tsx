import type { ButtonHTMLAttributes, Ref } from 'react'

type Variant = 'primary' | 'secondary' | 'danger' | 'ghost' | 'quietDanger'
type Size = 'md' | 'sm'

const VARIANTS: Record<Variant, string> = {
  primary:
    'bg-brand-600 bg-[linear-gradient(180deg,rgb(255_255_255/0.14),transparent)] text-snow shadow-glow hover:bg-brand-800 disabled:bg-brand-600/50 disabled:shadow-none',
  secondary: 'bg-white text-ink ring-1 ring-slate-300 hover:bg-slate-50 hover:ring-brand-500/60',
  danger: 'bg-red-600 text-snow hover:bg-danger-hover',
  ghost: 'text-slate-700 hover:bg-slate-100',
  /** A destructive action next to more common ones: recognizable, but not the loudest button on the card. */
  quietDanger: 'text-red-700 ring-1 ring-red-200 hover:bg-red-50',
}

const SIZES: Record<Size, string> = {
  md: 'min-h-11 px-4 py-2',
  sm: 'min-h-9 px-2.5 py-1 text-sm whitespace-nowrap',
}

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant
  size?: Size
  isLoading?: boolean
  ref?: Ref<HTMLButtonElement>
}

export function Button({ variant = 'primary', size = 'md', isLoading = false, className = '', children, onClick, ...props }: ButtonProps) {
  return (
    <button
      type="button"
      // Not the native `disabled`: that would drop keyboard focus while saving. Clicks are blocked below instead.
      aria-disabled={isLoading || undefined}
      aria-busy={isLoading || undefined}
      className={`inline-flex items-center justify-center gap-2 rounded-xl font-semibold transition enabled:active:scale-[0.97] disabled:cursor-not-allowed aria-disabled:cursor-progress aria-disabled:opacity-60 ${SIZES[size]} ${VARIANTS[variant]} ${className}`}
      {...props}
      onClick={(event) => {
        if (isLoading) {
          // Also stops the form submit, whether it came from this button or from Enter in a field.
          event.preventDefault()
          event.stopPropagation()
          return
        }
        onClick?.(event)
      }}
    >
      {isLoading ? (
        <span className="size-4 animate-spin rounded-full border-2 border-current border-t-transparent" aria-hidden="true" />
      ) : null}
      {children}
    </button>
  )
}

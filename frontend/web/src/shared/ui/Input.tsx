import type { InputHTMLAttributes, Ref } from 'react'
import { cn } from '@/shared/utils/cn'

export interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  hasError?: boolean
  ref?: Ref<HTMLInputElement>
}

export function Input({
  className,
  hasError = false,
  ref,
  ...props
}: InputProps) {
  return (
    <input
      ref={ref}
      aria-invalid={hasError || props['aria-invalid'] || undefined}
      className={cn(
        'h-9.5 w-full rounded-control border bg-canvas px-3 text-[14px] text-ink placeholder:text-placeholder transition-colors duration-150 focus:outline-none focus:ring-2 disabled:bg-sidebar disabled:text-muted',
        hasError
          ? 'border-danger-border focus:border-danger-text focus:ring-danger-bg'
          : 'border-border-input hover:border-border-card-hover focus:border-primary focus:ring-primary/20',
        className,
      )}
      {...props}
    />
  )
}

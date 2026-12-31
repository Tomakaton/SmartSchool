import type { Ref, TextareaHTMLAttributes } from 'react'
import { cn } from '@/shared/utils/cn'

export interface TextareaProps
  extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  hasError?: boolean
  ref?: Ref<HTMLTextAreaElement>
}

export function Textarea({
  className,
  hasError = false,
  ref,
  ...props
}: TextareaProps) {
  return (
    <textarea
      ref={ref}
      aria-invalid={hasError || props['aria-invalid'] || undefined}
      className={cn(
        'min-h-24 w-full resize-y rounded-control border bg-canvas px-3 py-2.5 text-[14px] leading-relaxed text-ink placeholder:text-placeholder transition-colors duration-150 focus:outline-none focus:ring-2 disabled:bg-sidebar disabled:text-muted',
        hasError
          ? 'border-danger-border focus:border-danger-text focus:ring-danger-bg'
          : 'border-border-input hover:border-border-card-hover focus:border-primary focus:ring-primary/20',
        className,
      )}
      {...props}
    />
  )
}

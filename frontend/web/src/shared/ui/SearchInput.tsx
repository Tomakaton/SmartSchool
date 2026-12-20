import type { InputHTMLAttributes, Ref } from 'react'
import { Search, X } from 'lucide-react'
import { cn } from '@/shared/utils/cn'

export interface SearchInputProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, 'type' | 'onChange'> {
  value: string
  onChange: (value: string) => void
  clearLabel?: string
  ref?: Ref<HTMLInputElement>
}

export function SearchInput({
  value,
  onChange,
  placeholder = 'חיפוש...',
  clearLabel = 'ניקוי חיפוש',
  disabled = false,
  className,
  ref,
  ...props
}: SearchInputProps) {
  return (
    <div className={cn('relative w-full', className)}>
      <Search
        size={16}
        strokeWidth={1.75}
        className="pointer-events-none absolute start-3 top-1/2 -translate-y-1/2 text-placeholder"
        aria-hidden="true"
      />
      <input
        ref={ref}
        type="search"
        value={value}
        disabled={disabled}
        placeholder={placeholder}
        onChange={(event) => onChange(event.target.value)}
        className="h-9.5 w-full rounded-control border border-border-input bg-canvas ps-9 pe-8 text-[14px] text-ink placeholder:text-placeholder transition-colors duration-150 hover:border-border-card-hover focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20 disabled:bg-sidebar disabled:text-muted [&::-webkit-search-cancel-button]:hidden"
        {...props}
      />
      {value.length > 0 && !disabled ? (
        <button
          type="button"
          onClick={() => onChange('')}
          aria-label={clearLabel}
          className="absolute end-2 top-1/2 inline-flex size-6 -translate-y-1/2 items-center justify-center rounded-control text-muted transition-colors hover:bg-nav-active hover:text-ink"
        >
          <X size={14} strokeWidth={1.75} aria-hidden="true" />
        </button>
      ) : null}
    </div>
  )
}

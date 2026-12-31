import { cn } from '@/shared/utils/cn'

export interface FilterPillOption<TValue extends string = string> {
  value: TValue
  label: string
  count?: number
}

export interface FilterPillsProps<TValue extends string = string> {
  options: readonly FilterPillOption<TValue>[]
  value: TValue
  onChange: (value: TValue) => void
  ariaLabel?: string
  className?: string
}

export function FilterPills<TValue extends string = string>({
  options,
  value,
  onChange,
  ariaLabel = 'סינון',
  className,
}: FilterPillsProps<TValue>) {
  return (
    <div
      role="group"
      aria-label={ariaLabel}
      className={cn('flex flex-wrap items-center gap-2', className)}
    >
      {options.map((option) => {
        const isActive = option.value === value

        return (
          <button
            key={option.value}
            type="button"
            aria-pressed={isActive}
            onClick={() => onChange(option.value)}
            className={cn(
              'inline-flex h-8 items-center justify-center gap-1 rounded-full border px-3.5 text-[13px] font-medium whitespace-nowrap transition-colors duration-150',
              isActive
                ? 'border-ink bg-ink text-primary-foreground'
                : 'border-border-input bg-canvas text-ink hover:border-border-card-hover hover:bg-row-hover',
            )}
          >
            <span>{option.label}</span>
            {typeof option.count === 'number' ? (
              <span className={cn(isActive ? 'opacity-90' : 'text-muted')}>
                ({option.count})
              </span>
            ) : null}
          </button>
        )
      })}
    </div>
  )
}

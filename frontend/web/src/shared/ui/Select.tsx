import * as RadixSelect from '@radix-ui/react-select'
import { Check, ChevronDown } from 'lucide-react'
import { cn } from '@/shared/utils/cn'

export interface SelectOption {
  value: string
  label: string
  description?: string
  disabled?: boolean
}

export interface SelectProps {
  id?: string
  name?: string
  value?: string
  defaultValue?: string
  onValueChange?: (value: string) => void
  options: readonly SelectOption[]
  placeholder?: string
  disabled?: boolean
  hasError?: boolean
  ariaLabel?: string
  className?: string
}

export function Select({
  id,
  name,
  value,
  defaultValue,
  onValueChange,
  options,
  placeholder = 'בחירה...',
  disabled = false,
  hasError = false,
  ariaLabel,
  className,
}: SelectProps) {
  return (
    <RadixSelect.Root
      dir="rtl"
      name={name}
      value={value}
      defaultValue={defaultValue}
      onValueChange={onValueChange}
      disabled={disabled}
    >
      <RadixSelect.Trigger
        id={id}
        aria-label={ariaLabel}
        aria-invalid={hasError || undefined}
        className={cn(
          'inline-flex h-9.5 w-full items-center justify-between gap-2 rounded-control border bg-canvas px-3 text-[14px] text-ink transition-colors duration-150 focus:outline-none focus:ring-2 disabled:bg-sidebar disabled:text-muted data-[placeholder]:text-placeholder',
          hasError
            ? 'border-danger-border focus:border-danger-text focus:ring-danger-bg'
            : 'border-border-input hover:border-border-card-hover focus:border-primary focus:ring-primary/20',
          className,
        )}
      >
        <RadixSelect.Value placeholder={placeholder} />
        <RadixSelect.Icon asChild>
          <ChevronDown
            size={16}
            strokeWidth={1.75}
            className="shrink-0 text-muted"
            aria-hidden="true"
          />
        </RadixSelect.Icon>
      </RadixSelect.Trigger>

      <RadixSelect.Portal>
        <RadixSelect.Content
          position="popper"
          sideOffset={6}
          className="z-50 max-h-70 min-w-(--radix-select-trigger-width) overflow-hidden rounded-menu border border-border-card bg-canvas p-1.5 shadow-menu"
        >
          <RadixSelect.Viewport className="flex flex-col gap-0.5">
            {options.map((option) => (
              <RadixSelect.Item
                key={option.value}
                value={option.value}
                disabled={option.disabled}
                className="relative flex cursor-pointer select-none items-center justify-between gap-3 rounded-menu-item px-3 py-2 text-start text-[14px] text-ink outline-none transition-colors data-[disabled]:pointer-events-none data-[disabled]:opacity-50 data-[highlighted]:bg-sidebar data-[state=checked]:bg-sidebar"
              >
                <div className="min-w-0">
                  <RadixSelect.ItemText>{option.label}</RadixSelect.ItemText>
                  {option.description ? (
                    <p className="mt-0.5 text-[12px] text-muted">
                      {option.description}
                    </p>
                  ) : null}
                </div>
                <RadixSelect.ItemIndicator className="shrink-0 text-primary">
                  <Check size={16} strokeWidth={2} aria-hidden="true" />
                </RadixSelect.ItemIndicator>
              </RadixSelect.Item>
            ))}
          </RadixSelect.Viewport>
        </RadixSelect.Content>
      </RadixSelect.Portal>
    </RadixSelect.Root>
  )
}

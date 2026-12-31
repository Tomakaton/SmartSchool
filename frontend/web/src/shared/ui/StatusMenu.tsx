import type { ReactNode } from 'react'
import * as DropdownMenu from '@radix-ui/react-dropdown-menu'
import { Check } from 'lucide-react'
import { cn } from '@/shared/utils/cn'
import type { StatusTone } from './StatusBadge'

const STATUS_DOT_STYLES: Record<StatusTone, string> = {
  active: 'bg-status-active-dot',
  pending: 'bg-status-pending-dot',
  rejected: 'bg-status-rejected-dot',
  info: 'bg-primary',
  archived: 'bg-status-archived-dot',
}

export interface StatusMenuOption<TValue extends string = string> {
  value: TValue
  label: string
  description: string
  tone: StatusTone
  disabled?: boolean
}

export interface StatusMenuProps<TValue extends string = string> {
  trigger: ReactNode
  title: string
  value: TValue
  options: readonly StatusMenuOption<TValue>[]
  onSelect: (value: TValue) => void
  footerNote?: string
  align?: 'start' | 'center' | 'end'
  open?: boolean
  onOpenChange?: (open: boolean) => void
  disabled?: boolean
}

export function StatusMenu<TValue extends string = string>({
  trigger,
  title,
  value,
  options,
  onSelect,
  footerNote,
  align = 'end',
  open,
  onOpenChange,
  disabled = false,
}: StatusMenuProps<TValue>) {
  return (
    <DropdownMenu.Root dir="rtl" open={open} onOpenChange={onOpenChange}>
      <DropdownMenu.Trigger asChild disabled={disabled}>
        {trigger}
      </DropdownMenu.Trigger>

      <DropdownMenu.Portal>
        <DropdownMenu.Content
          align={align}
          sideOffset={8}
          className="z-50 w-66 overflow-hidden rounded-menu border border-border-card bg-canvas shadow-menu"
        >
          <DropdownMenu.Label className="px-3.5 pt-3 pb-1.5 text-[12px] font-semibold text-muted">
            {title}
          </DropdownMenu.Label>

          <div className="flex flex-col gap-1 p-2 pt-1">
            {options.map((option) => {
              const isSelected = option.value === value

              return (
                <DropdownMenu.Item
                  key={option.value}
                  disabled={option.disabled}
                  onSelect={() => {
                    if (!isSelected) {
                      onSelect(option.value)
                    }
                  }}
                  className={cn(
                    'flex cursor-pointer select-none items-start gap-2.5 rounded-menu-item border px-2.5 py-2 text-start outline-none transition-colors data-[disabled]:pointer-events-none data-[disabled]:opacity-50',
                    isSelected
                      ? 'border-border-shell bg-sidebar'
                      : 'border-transparent data-highlighted:bg-sidebar/80',
                  )}
                >
                  <span
                    className={cn(
                      'mt-1.5 size-2 shrink-0 rounded-full',
                      STATUS_DOT_STYLES[option.tone],
                    )}
                    aria-hidden="true"
                  />

                  <div className="min-w-0 flex-1">
                    <div className="text-[14px] leading-snug font-medium text-ink">
                      {option.label}
                    </div>
                    <div className="mt-0.5 text-[12px] leading-snug text-muted">
                      {option.description}
                    </div>
                  </div>

                  {isSelected ? (
                    <Check
                      size={16}
                      strokeWidth={2}
                      className="mt-0.5 shrink-0 text-primary"
                      aria-hidden="true"
                    />
                  ) : null}
                </DropdownMenu.Item>
              )
            })}
          </div>

          {footerNote ? (
            <div className="border-t border-border-divider bg-sidebar px-3.5 py-2.5 text-[11px] leading-snug text-muted">
              {footerNote}
            </div>
          ) : null}
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  )
}

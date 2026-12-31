import type { ReactNode } from 'react'
import * as DropdownMenu from '@radix-ui/react-dropdown-menu'
import type { LucideIcon } from 'lucide-react'
import { cn } from '@/shared/utils/cn'

export interface PopoverMenuItem {
  id: string
  label: string
  description?: string
  icon?: LucideIcon
  tone?: 'default' | 'danger'
  disabled?: boolean
  onSelect: () => void
}

export interface PopoverMenuProps {
  trigger: ReactNode
  items: readonly PopoverMenuItem[]
  header?: string
  footer?: ReactNode
  align?: 'start' | 'center' | 'end'
  sideOffset?: number
  open?: boolean
  onOpenChange?: (open: boolean) => void
  contentClassName?: string
}

export function PopoverMenu({
  trigger,
  items,
  header,
  footer,
  align = 'end',
  sideOffset = 6,
  open,
  onOpenChange,
  contentClassName,
}: PopoverMenuProps) {
  return (
    <DropdownMenu.Root dir="rtl" open={open} onOpenChange={onOpenChange}>
      <DropdownMenu.Trigger asChild>{trigger}</DropdownMenu.Trigger>

      <DropdownMenu.Portal>
        <DropdownMenu.Content
          align={align}
          sideOffset={sideOffset}
          className={cn(
            'z-50 min-w-55 overflow-hidden rounded-menu border border-border-card bg-canvas shadow-menu',
            contentClassName,
          )}
        >
          {header ? (
            <DropdownMenu.Label className="px-3.5 pt-3 pb-1.5 text-[12px] font-semibold text-muted">
              {header}
            </DropdownMenu.Label>
          ) : null}

          <div className="flex flex-col gap-0.5 p-1.5">
            {items.map((item) => {
              const Icon = item.icon
              const isDanger = item.tone === 'danger'

              return (
                <DropdownMenu.Item
                  key={item.id}
                  disabled={item.disabled}
                  onSelect={item.onSelect}
                  className={cn(
                    'flex cursor-pointer select-none items-start gap-2.5 rounded-menu-item px-2.5 py-2 text-start outline-none transition-colors data-disabled:pointer-events-none data-[disabled]:opacity-50',
                    isDanger
                      ? 'text-danger-text data-highlighted:bg-danger-bg'
                      : 'text-ink data-highlighted:bg-sidebar',
                  )}
                >
                  {Icon ? (
                    <Icon
                      size={16}
                      strokeWidth={1.75}
                      className={cn(
                        'mt-0.5 shrink-0',
                        isDanger ? 'text-danger-text' : 'text-muted',
                      )}
                      aria-hidden="true"
                    />
                  ) : null}
                  <div className="min-w-0">
                    <div className="text-[14px] leading-snug font-medium">
                      {item.label}
                    </div>
                    {item.description ? (
                      <div className="mt-0.5 text-[12px] leading-snug text-muted">
                        {item.description}
                      </div>
                    ) : null}
                  </div>
                </DropdownMenu.Item>
              )
            })}
          </div>

          {footer ? (
            <div className="border-t border-border-divider bg-sidebar px-3.5 py-2.5 text-[11px] leading-snug text-muted">
              {footer}
            </div>
          ) : null}
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  )
}

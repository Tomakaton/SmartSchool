import type { KeyboardEvent, MouseEvent, ReactNode } from 'react'
import { ChevronLeft, MoreHorizontal } from 'lucide-react'
import { cn } from '@/shared/utils/cn'

export interface ClickableCardRowProps {
  children: ReactNode
  onClick?: () => void
  active?: boolean
  disabled?: boolean
  trailing?: 'chevron' | 'menu' | 'none' | ReactNode
  ariaLabel?: string
  className?: string
}

export function ClickableCardRow({
  children,
  onClick,
  active = false,
  disabled = false,
  trailing = 'chevron',
  ariaLabel,
  className,
}: ClickableCardRowProps) {
  const isInteractive = Boolean(onClick) && !disabled

  const handleClick = (event: MouseEvent<HTMLDivElement>) => {
    if (!isInteractive || !onClick) return
    const target = event.target as HTMLElement
    if (target.closest('button, a, input, select, textarea, [role="menuitem"]')) {
      return
    }
    onClick()
  }

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (!isInteractive || !onClick) return
    if (event.target !== event.currentTarget) return
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      onClick()
    }
  }

  const renderTrailing = () => {
    if (trailing === 'none') return null

    if (trailing === 'chevron') {
      return (
        <span
          className={cn(
            'inline-flex size-7 shrink-0 items-center justify-center rounded-md text-placeholder transition-colors duration-150 group-hover:text-ink group-focus-visible:text-ink',
            active && 'bg-nav-active text-ink',
          )}
          aria-hidden="true"
        >
          <ChevronLeft size={18} strokeWidth={1.75} />
        </span>
      )
    }

    if (trailing === 'menu') {
      return (
        <span
          className={cn(
            'inline-flex size-7 shrink-0 items-center justify-center rounded-md text-placeholder transition-colors duration-150 group-hover:bg-nav-active group-hover:text-ink group-focus-visible:bg-nav-active group-focus-visible:text-ink',
            active && 'bg-nav-active text-ink',
          )}
          aria-hidden="true"
        >
          <MoreHorizontal size={18} strokeWidth={1.75} />
        </span>
      )
    }

    return <div className="shrink-0">{trailing}</div>
  }

  return (
    <div
      role={isInteractive ? 'button' : undefined}
      tabIndex={isInteractive ? 0 : undefined}
      aria-label={ariaLabel}
      aria-disabled={disabled || undefined}
      onClick={handleClick}
      onKeyDown={handleKeyDown}
      className={cn(
        'group relative flex min-h-15.5 w-full items-center gap-4 rounded-card border px-5 py-3 text-start transition-all duration-150',
        active
          ? 'border-border-card-hover bg-row-hover shadow-card-hover'
          : 'border-border-card bg-canvas shadow-card',
        isInteractive &&
          'cursor-pointer hover:border-border-card-hover hover:bg-row-hover hover:shadow-card-hover focus-visible:border-border-card-hover focus-visible:bg-row-hover focus-visible:shadow-card-hover',
        disabled && 'pointer-events-none opacity-60',
        className,
      )}
    >
      {/* Start-edge (RTL right) active/hover accent bar */}
      <span
        aria-hidden="true"
        className={cn(
          'pointer-events-none absolute start-0 top-1/2 h-9.5 w-1 -translate-y-1/2 rounded-xs bg-primary transition-opacity duration-150',
          active
            ? 'opacity-100'
            : isInteractive
              ? 'opacity-0 group-hover:opacity-100 group-focus-visible:opacity-100'
              : 'opacity-0',
        )}
      />

      <div className="min-w-0 flex-1">{children}</div>

      {renderTrailing()}
    </div>
  )
}

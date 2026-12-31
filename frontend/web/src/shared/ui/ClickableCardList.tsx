import type { ReactNode } from 'react'
import { cn } from '@/shared/utils/cn'

export interface ClickableCardListColumn {
  id: string
  label: string
  className?: string
}

export interface ClickableCardListProps {
  columns?: readonly ClickableCardListColumn[]
  gridClassName?: string
  hint?: string
  hasTrailingColumn?: boolean
  children: ReactNode
  className?: string
}

export function ClickableCardList({
  columns,
  gridClassName,
  hint,
  hasTrailingColumn = true,
  children,
  className,
}: ClickableCardListProps) {
  return (
    <div className={cn('flex flex-col', className)}>
      {hint ? (
        <p className="mb-2 text-end text-[12px] text-placeholder">{hint}</p>
      ) : null}

      {columns && columns.length > 0 ? (
        <div
          aria-hidden="true"
          className="mb-2.5 flex items-center gap-4 px-5 text-[12px] font-semibold text-muted"
        >
          <div className={cn('grid min-w-0 flex-1 items-center gap-4', gridClassName)}>
            {columns.map((column) => (
              <span key={column.id} className={cn('truncate', column.className)}>
                {column.label}
              </span>
            ))}
          </div>
          {hasTrailingColumn ? <span className="size-7 shrink-0" /> : null}
        </div>
      ) : null}

      <div className="flex flex-col gap-2.5">{children}</div>
    </div>
  )
}

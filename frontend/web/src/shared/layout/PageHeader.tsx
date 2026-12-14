import type { ReactNode } from 'react'
import { cn } from '@/shared/utils/cn'

export interface PageHeaderProps {
  title: string
  subtitle?: string
  actions?: ReactNode
  className?: string
}

export function PageHeader({
  title,
  subtitle,
  actions,
  className,
}: PageHeaderProps) {
  return (
    <div
      className={cn(
        'flex flex-wrap items-start justify-between gap-4',
        className,
      )}
    >
      <div className="min-w-0">
        <h1 className="text-[30px] leading-tight font-bold text-ink">
          {title}
        </h1>
        {subtitle ? (
          <p className="mt-1.5 text-[14px] leading-normal font-normal text-muted">
            {subtitle}
          </p>
        ) : null}
      </div>
      {actions ? (
        <div className="flex shrink-0 items-center gap-2.5 pt-1">{actions}</div>
      ) : null}
    </div>
  )
}

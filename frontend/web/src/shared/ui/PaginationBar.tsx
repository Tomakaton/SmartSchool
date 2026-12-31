import { cn } from '@/shared/utils/cn'

export interface PaginationBarProps {
  page: number
  totalPages: number
  onPageChange: (page: number) => void
  summary?: string
  previousLabel?: string
  nextLabel?: string
  className?: string
}

type PageSlot = number | 'ellipsis-start' | 'ellipsis-end'

function buildPageSlots(currentPage: number, totalPages: number): PageSlot[] {
  if (totalPages <= 7) {
    return Array.from({ length: totalPages }, (_, index) => index + 1)
  }

  const slots: PageSlot[] = [1]
  const start = Math.max(2, currentPage - 1)
  const end = Math.min(totalPages - 1, currentPage + 1)

  if (start > 2) {
    slots.push('ellipsis-start')
  }

  for (let p = start; p <= end; p += 1) {
    slots.push(p)
  }

  if (end < totalPages - 1) {
    slots.push('ellipsis-end')
  }

  slots.push(totalPages)
  return slots
}

export function PaginationBar({
  page,
  totalPages,
  onPageChange,
  summary,
  previousLabel = 'הקודם',
  nextLabel = 'הבא',
  className,
}: PaginationBarProps) {
  if (totalPages <= 1) {
    return null
  }

  const slots = buildPageSlots(page, totalPages)
  const canGoPrevious = page > 1
  const canGoNext = page < totalPages

  return (
    <nav
      aria-label="ניווט בין עמודים"
      className={cn(
        'flex flex-wrap items-center justify-between gap-4 border-t border-border-divider pt-3.5',
        className,
      )}
    >
      <div className="text-[13px] text-muted">
        {summary ?? `עמוד ${page} מתוך ${totalPages}`}
      </div>

      <div className="flex items-center gap-1.5">
        <button
          type="button"
          disabled={!canGoPrevious}
          onClick={() => onPageChange(page - 1)}
          className="inline-flex h-8 min-w-18.5 items-center justify-center rounded-control border border-border-input bg-canvas px-3 text-[13px] font-medium text-ink transition-colors duration-150 hover:border-border-card-hover hover:bg-row-hover disabled:pointer-events-none disabled:text-placeholder"
        >
          {previousLabel}
        </button>

        {slots.map((slot) => {
          if (typeof slot !== 'number') {
            return (
              <span
                key={slot}
                aria-hidden="true"
                className="inline-flex size-8 items-center justify-center text-[13px] text-muted"
              >
                …
              </span>
            )
          }

          const isCurrent = slot === page

          return (
            <button
              key={slot}
              type="button"
              aria-current={isCurrent ? 'page' : undefined}
              onClick={() => onPageChange(slot)}
              className={cn(
                'inline-flex size-8 items-center justify-center rounded-control border text-[13px] font-medium transition-colors duration-150',
                isCurrent
                  ? 'border-primary bg-primary text-primary-foreground'
                  : 'border-border-input bg-canvas text-ink hover:border-border-card-hover hover:bg-row-hover',
              )}
            >
              {slot}
            </button>
          )
        })}

        <button
          type="button"
          disabled={!canGoNext}
          onClick={() => onPageChange(page + 1)}
          className="inline-flex h-8 min-w-17 items-center justify-center rounded-control border border-border-input bg-canvas px-3 text-[13px] font-medium text-ink transition-colors duration-150 hover:border-border-card-hover hover:bg-row-hover disabled:pointer-events-none disabled:text-placeholder"
        >
          {nextLabel}
        </button>
      </div>
    </nav>
  )
}

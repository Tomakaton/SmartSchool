import { cn } from '@/shared/utils/cn'

export type StatusTone = 'active' | 'pending' | 'rejected' | 'info' | 'archived'

const STATUS_BADGE_STYLES: Record<
  StatusTone,
  { container: string; dot: string }
> = {
  active: {
    container: 'bg-status-active-bg text-status-active-text',
    dot: 'bg-status-active-dot',
  },
  pending: {
    container: 'bg-status-pending-bg text-status-pending-text',
    dot: 'bg-status-pending-dot',
  },
  rejected: {
    container: 'bg-status-rejected-bg text-status-rejected-text',
    dot: 'bg-status-rejected-dot',
  },
  info: {
    container: 'bg-status-info-bg text-status-info-text',
    dot: 'bg-primary',
  },
  archived: {
    container: 'bg-status-archived-bg text-status-archived-text',
    dot: 'bg-status-archived-dot',
  },
}

export interface StatusBadgeProps {
  tone: StatusTone
  label: string
  withDot?: boolean
  className?: string
}

export function StatusBadge({
  tone,
  label,
  withDot = false,
  className,
}: StatusBadgeProps) {
  const styles = STATUS_BADGE_STYLES[tone]

  return (
    <span
      className={cn(
        'inline-flex h-6.5 items-center gap-1.5 rounded-full px-3 text-[13px] font-medium whitespace-nowrap',
        styles.container,
        className,
      )}
    >
      {withDot ? (
        <span
          className={cn('size-1.5 shrink-0 rounded-full', styles.dot)}
          aria-hidden="true"
        />
      ) : null}
      <span>{label}</span>
    </span>
  )
}

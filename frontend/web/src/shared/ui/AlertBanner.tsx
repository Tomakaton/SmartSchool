import type { ReactNode } from 'react'
import { AlertCircle, CheckCircle2, Info, AlertTriangle } from 'lucide-react'
import { cn } from '@/shared/utils/cn'

export type AlertBannerTone = 'error' | 'success' | 'info' | 'warning'

const TONE_STYLES: Record<
  AlertBannerTone,
  { container: string; icon: typeof AlertCircle }
> = {
  error: {
    container: 'border-danger-border bg-danger-bg text-danger-text',
    icon: AlertCircle,
  },
  success: {
    container:
      'border-status-active-dot/30 bg-status-active-bg text-status-active-text',
    icon: CheckCircle2,
  },
  warning: {
    container:
      'border-status-pending-dot/30 bg-status-pending-bg text-status-pending-text',
    icon: AlertTriangle,
  },
  info: {
    container: 'border-primary/25 bg-status-info-bg text-status-info-text',
    icon: Info,
  },
}

export interface AlertBannerProps {
  tone?: AlertBannerTone
  title?: string
  children: ReactNode
  action?: ReactNode
  className?: string
}

export function AlertBanner({
  tone = 'error',
  title,
  children,
  action,
  className,
}: AlertBannerProps) {
  const { container, icon: Icon } = TONE_STYLES[tone]

  return (
    <div
      role={tone === 'error' || tone === 'warning' ? 'alert' : 'status'}
      className={cn(
        'flex items-start gap-3 rounded-card border px-4 py-3 text-[14px]',
        container,
        className,
      )}
    >
      <Icon
        size={18}
        strokeWidth={1.75}
        className="mt-0.5 shrink-0"
        aria-hidden="true"
      />
      <div className="min-w-0 flex-1">
        {title ? <p className="font-semibold">{title}</p> : null}
        <div className={cn(title && 'mt-0.5')}>{children}</div>
      </div>
      {action ? <div className="shrink-0">{action}</div> : null}
    </div>
  )
}

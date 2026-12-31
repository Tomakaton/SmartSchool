import type { HTMLAttributes } from 'react'
import { cn } from '@/shared/utils/cn'

export type SkeletonProps = HTMLAttributes<HTMLDivElement>

export function Skeleton({ className, ...props }: SkeletonProps) {
  return (
    <div
      aria-hidden="true"
      className={cn(
        'animate-pulse rounded-control bg-nav-active',
        className,
      )}
      {...props}
    />
  )
}

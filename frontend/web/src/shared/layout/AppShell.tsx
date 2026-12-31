import { type ReactNode, useState } from 'react'
import { NavLink } from 'react-router-dom'
import { Menu, User, X, type LucideIcon } from 'lucide-react'
import { cn } from '@/shared/utils/cn'

export interface NavItemConfig {
  id: string
  label: string
  to: string
  icon: LucideIcon
  badgeCount?: number
  end?: boolean
}

export interface ShellUser {
  fullName: string
  roleLabel: string
  avatarUrl?: string | null
}

export interface AppShellProps {
  user: ShellUser
  navItems: readonly NavItemConfig[]
  onProfileClick?: () => void
  secondarySidebar?: ReactNode
  secondarySidebarLabel?: string
  topbarEnd?: ReactNode
  children: ReactNode
}

function SidebarNavList({
  navItems,
  onNavigate,
}: {
  navItems: readonly NavItemConfig[]
  onNavigate?: () => void
}) {
  return (
    <nav aria-label="ניווט ראשי" className="flex flex-col gap-1 px-2 py-3">
      {navItems.map((item) => {
        const Icon = item.icon
        return (
          <NavLink
            key={item.id}
            to={item.to}
            end={item.end}
            onClick={onNavigate}
            className={({ isActive }) =>
              cn(
                'flex h-8.5 items-center gap-3 rounded-control px-3 text-[15px] text-ink transition-colors duration-150',
                isActive
                  ? 'bg-nav-active font-semibold'
                  : 'bg-transparent font-normal hover:bg-nav-active/60',
              )
            }
          >
            <Icon
              size={18}
              strokeWidth={1.75}
              className="shrink-0 text-ink"
              aria-hidden="true"
            />
            <span className="truncate">{item.label}</span>
            {typeof item.badgeCount === 'number' && item.badgeCount > 0 ? (
              <span
                className="ms-auto inline-flex h-5.5 min-w-6.5 items-center justify-center rounded-full bg-status-pending-bg px-2 text-[12px] font-medium text-status-pending-text"
                aria-label={`${item.badgeCount} פריטים ממתינים`}
              >
                {item.badgeCount}
              </span>
            ) : null}
          </NavLink>
        )
      })}
    </nav>
  )
}

export function AppShell({
  user,
  navItems,
  onProfileClick,
  secondarySidebar,
  secondarySidebarLabel = 'ניווט משני',
  topbarEnd,
  children,
}: AppShellProps) {
  const [mobileNavOpen, setMobileNavOpen] = useState(false)

  const profileContent = (
    <>
      <span className="flex size-15 shrink-0 items-center justify-center overflow-hidden rounded-full bg-avatar text-ink">
        {user.avatarUrl ? (
          <img
            src={user.avatarUrl}
            alt={user.fullName}
            className="size-full object-cover"
          />
        ) : (
          <User size={28} strokeWidth={1.75} aria-hidden="true" />
        )}
      </span>
      <span className="flex min-w-0 flex-col items-start text-start">
        <span className="truncate text-[22px] leading-tight font-semibold text-ink">
          {user.fullName}
        </span>
        <span className="truncate text-[15px] leading-tight font-normal text-muted">
          {user.roleLabel}
        </span>
      </span>
    </>
  )

  return (
    <div className="flex min-h-dvh flex-col bg-canvas text-ink">
      {/* Top Bar */}
      <header className="sticky top-0 z-30 flex h-(--shell-topbar-height) shrink-0 items-center justify-between border-b border-border-shell bg-topbar px-2.5 lg:px-2.5">
        <div className="flex min-w-0 items-center gap-2.5">
          <button
            type="button"
            onClick={() => setMobileNavOpen((open) => !open)}
            className="inline-flex size-10 items-center justify-center rounded-control text-ink hover:bg-nav-active lg:hidden"
            aria-label={mobileNavOpen ? 'סגירת תפריט ניווט' : 'פתיחת תפריט ניווט'}
            aria-expanded={mobileNavOpen}
          >
            {mobileNavOpen ? (
              <X size={20} strokeWidth={1.75} aria-hidden="true" />
            ) : (
              <Menu size={20} strokeWidth={1.75} aria-hidden="true" />
            )}
          </button>

          {onProfileClick ? (
            <button
              type="button"
              onClick={onProfileClick}
              className="flex min-w-0 items-center gap-2.5 rounded-card p-1 text-start transition-colors duration-150 hover:bg-nav-active/60"
              aria-label={`הגדרות פרופיל עבור ${user.fullName}`}
            >
              {profileContent}
            </button>
          ) : (
            <div className="flex min-w-0 items-center gap-2.5 p-1">
              {profileContent}
            </div>
          )}
        </div>

        {topbarEnd ? (
          <div className="flex shrink-0 items-center gap-2 pe-4">{topbarEnd}</div>
        ) : null}
      </header>

      {/* Mobile Primary Navigation Drawer */}
      {mobileNavOpen ? (
        <div className="fixed inset-0 z-40 flex lg:hidden">
          <button
            type="button"
            aria-label="סגירת תפריט"
            onClick={() => setMobileNavOpen(false)}
            className="fixed inset-0 bg-black/25"
          />
          <aside className="relative z-10 flex h-full w-[min(340px,85vw)] flex-col border-e border-border-shell bg-sidebar pt-4 shadow-modal">
            <div className="flex items-center justify-between border-b border-border-shell px-4 pb-3">
              <span className="text-[15px] font-semibold text-ink">תפריט</span>
              <button
                type="button"
                onClick={() => setMobileNavOpen(false)}
                className="inline-flex size-8 items-center justify-center rounded-control text-muted hover:bg-nav-active hover:text-ink"
                aria-label="סגירת תפריט"
              >
                <X size={18} strokeWidth={1.75} aria-hidden="true" />
              </button>
            </div>
            <div className="flex-1 overflow-y-auto">
              <SidebarNavList
                navItems={navItems}
                onNavigate={() => setMobileNavOpen(false)}
              />
            </div>
          </aside>
        </div>
      ) : null}

      {/* Body Columns: Primary Sidebar + Optional Secondary Sidebar + Main Content */}
      <div className="flex min-h-0 flex-1">
        <aside className="hidden w-(--shell-sidebar-width) shrink-0 border-e border-border-shell bg-sidebar lg:block">
          <div className="sticky top-(--shell-topbar-height) max-h-[calc(100dvh-var(--shell-topbar-height))] overflow-y-auto">
            <SidebarNavList navItems={navItems} />
          </div>
        </aside>

        {secondarySidebar ? (
          <aside
            aria-label={secondarySidebarLabel}
            className="hidden w-(--shell-secondary-sidebar-width) shrink-0 border-e border-border-shell bg-canvas xl:block"
          >
            <div className="sticky top-(--shell-topbar-height) max-h-[calc(100dvh-var(--shell-topbar-height))] overflow-y-auto">
              {secondarySidebar}
            </div>
          </aside>
        ) : null}

        <main className="min-w-0 flex-1 bg-canvas px-6 pt-8 pb-10 md:px-10 xl:px-(--shell-content-padding-x)">
          {children}
        </main>
      </div>
    </div>
  )
}

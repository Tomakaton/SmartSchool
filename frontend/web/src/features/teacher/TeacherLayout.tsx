import { useState } from 'react'
import {
  ArrowRight,
  BookOpen,
  ClipboardCheck,
  FileCheck2,
  GraduationCap,
} from 'lucide-react'
import { Link, NavLink, Outlet, useParams } from 'react-router-dom'
import { useAuth } from '@/app/authContextValue'
import { AccountSettingsModal } from '@/features/auth/components/AccountSettingsModal'
import { AppShell, type NavItemConfig } from '@/shared/layout'
import { EmptyState } from '@/shared/ui'
import { cn } from '@/shared/utils/cn'
import { formatFullName } from '@/shared/utils/formatters'
import {
  useAggregatedTeacherJustifications,
  useTeacherCourseOfferings,
} from './queries'
import type { TeacherScope } from './types'
import { useTeacherScope } from './useTeacherScope'

function TeacherClassSecondarySidebar({
  scope,
  classId,
}: {
  scope: TeacherScope
  classId: string
}) {
  const offeringsQuery = useTeacherCourseOfferings(scope)
  const offerings = offeringsQuery.data ?? []
  const currentOffering = offerings.find((o) => o.id === classId)

  return (
    <div className="flex flex-col gap-5 p-5">
      <Link
        to="/teacher/classes"
        className="inline-flex items-center gap-1.5 text-[13px] font-medium text-muted transition-colors hover:text-ink"
      >
        <ArrowRight size={15} strokeWidth={1.75} aria-hidden="true" />
        חזרה לכל הכיתות
      </Link>

      <div>
        <p className="text-[12px] font-semibold text-muted">כיתה נבחרת</p>
        <h2 className="mt-1 text-[20px] font-bold text-ink">
          {currentOffering
            ? `${currentOffering.courseName} · ${currentOffering.name}`
            : 'טוען כיתה...'}
        </h2>
        {currentOffering ? (
          <p className="mt-0.5 text-[13px] text-muted">
            שכבה {currentOffering.gradeLevel} · {currentOffering.units} יח״ל ·{' '}
            {currentOffering.studentCount} תלמידים
          </p>
        ) : null}
      </div>

      <nav aria-label="ניווט כיתה" className="flex flex-col gap-1">
        <NavLink
          to={`/teacher/classes/${classId}/attendance`}
          className={({ isActive }) =>
            cn(
              'flex h-9 items-center gap-2.5 rounded-control px-3 text-[14px] text-ink transition-colors',
              isActive
                ? 'bg-nav-active font-semibold'
                : 'hover:bg-nav-active/60',
            )
          }
        >
          <ClipboardCheck size={17} strokeWidth={1.75} aria-hidden="true" />
          <span>נוכחות ואירועי שיעור</span>
        </NavLink>

        <NavLink
          to={`/teacher/classes/${classId}/assessments`}
          className={({ isActive }) =>
            cn(
              'flex h-9 items-center gap-2.5 rounded-control px-3 text-[14px] text-ink transition-colors',
              isActive
                ? 'bg-nav-active font-semibold'
                : 'hover:bg-nav-active/60',
            )
          }
        >
          <GraduationCap size={17} strokeWidth={1.75} aria-hidden="true" />
          <span>מבחנים וציונים</span>
        </NavLink>
      </nav>

      {offerings.length > 1 ? (
        <div className="border-t border-border-divider pt-4">
          <p className="mb-2 text-[12px] font-semibold text-muted">
            מעבר מהיר בין כיתות
          </p>
          <div className="flex flex-col gap-1">
            {offerings.map((offering) => (
              <Link
                key={offering.id}
                to={`/teacher/classes/${offering.id}/attendance`}
                className={cn(
                  'flex items-center justify-between gap-2 rounded-control px-3 py-2 text-[13px] transition-colors',
                  offering.id === classId
                    ? 'bg-sidebar font-semibold text-ink'
                    : 'text-muted hover:bg-row-hover hover:text-ink',
                )}
              >
                <span className="truncate">{offering.courseName}</span>
                <span className="shrink-0 text-[12px]">{offering.name}</span>
              </Link>
            ))}
          </div>
        </div>
      ) : null}
    </div>
  )
}

export function TeacherLayout() {
  const { user } = useAuth()
  const { scope, institutionName } = useTeacherScope()
  const { classId } = useParams<{ classId?: string }>()
  const [settingsOpen, setSettingsOpen] = useState(false)

  const pendingJustifications = useAggregatedTeacherJustifications(scope, false)
  const pendingCount = pendingJustifications.data?.length

  const roleLabel = institutionName ? `מורה · ${institutionName}` : 'מורה'

  const navItems: NavItemConfig[] = [
    {
      id: 'classes',
      label: 'הכיתות שלי',
      to: '/teacher/classes',
      icon: BookOpen,
    },
    {
      id: 'justifications',
      label: 'בקשות הצדקה',
      to: '/teacher/justifications',
      icon: FileCheck2,
      badgeCount: pendingCount,
    },
  ]

  return (
    <>
      <AppShell
        user={{
          fullName: formatFullName(
            user?.firstName,
            user?.lastName,
            user?.email ?? 'מורה',
          ),
          roleLabel,
        }}
        navItems={navItems}
        onProfileClick={() => setSettingsOpen(true)}
        secondarySidebar={
          scope && classId ? (
            <TeacherClassSecondarySidebar scope={scope} classId={classId} />
          ) : undefined
        }
        secondarySidebarLabel="ניווט כיתה"
      >
        {!scope ? (
          <EmptyState
            icon={BookOpen}
            title="לא נמצא שיוך פעיל כמורה"
            description="לחשבון המחובר אין כרגע הרשאת מורה (TEACHER) פעילה במוסד חינוך."
            action={
              <Link
                to="/portal"
                className="inline-flex h-9.5 items-center justify-center rounded-control border border-border-input bg-canvas px-4 text-[14px] font-medium text-ink transition-colors duration-150 hover:border-border-card-hover hover:bg-row-hover"
              >
                חזרה לבחירת פורטל
              </Link>
            }
          />
        ) : (
          <>
            {classId ? (
              <div className="mb-6 flex flex-wrap items-center gap-2 border-b border-border-divider pb-3 xl:hidden">
                <NavLink
                  to={`/teacher/classes/${classId}/attendance`}
                  className={({ isActive }) =>
                    cn(
                      'inline-flex h-8 items-center gap-1.5 rounded-full border px-3.5 text-[13px] font-medium transition-colors',
                      isActive
                        ? 'border-ink bg-ink text-primary-foreground'
                        : 'border-border-input bg-canvas text-ink hover:bg-row-hover',
                    )
                  }
                >
                  נוכחות ואירועי שיעור
                </NavLink>
                <NavLink
                  to={`/teacher/classes/${classId}/assessments`}
                  className={({ isActive }) =>
                    cn(
                      'inline-flex h-8 items-center gap-1.5 rounded-full border px-3.5 text-[13px] font-medium transition-colors',
                      isActive
                        ? 'border-ink bg-ink text-primary-foreground'
                        : 'border-border-input bg-canvas text-ink hover:bg-row-hover',
                    )
                  }
                >
                  מבחנים וציונים
                </NavLink>
              </div>
            ) : null}

            <Outlet />
          </>
        )}
      </AppShell>

      <AccountSettingsModal
        open={settingsOpen}
        onOpenChange={setSettingsOpen}
      />
    </>
  )
}

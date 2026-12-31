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
import { cn } from '@/shared/utils/cn'
import { formatFullName } from '@/shared/utils/formatters'
import {
  useTeacherClasses,
  useTeacherJustificationRequests,
} from './queries'

function TeacherClassSecondarySidebar({ classId }: { classId: string }) {
  const classesQuery = useTeacherClasses()
  const classes = classesQuery.data ?? []
  const currentClass = classes.find((cls) => cls.id === classId)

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
          {currentClass
            ? `${currentClass.subject} · ${currentClass.name}`
            : 'טוען כיתה...'}
        </h2>
        {currentClass ? (
          <p className="mt-0.5 text-[13px] text-muted">
            חדר {currentClass.room} · {currentClass.studentCount} תלמידים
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

      {classes.length > 1 ? (
        <div className="border-t border-border-divider pt-4">
          <p className="mb-2 text-[12px] font-semibold text-muted">
            מעבר מהיר בין כיתות
          </p>
          <div className="flex flex-col gap-1">
            {classes.map((cls) => (
              <Link
                key={cls.id}
                to={`/teacher/classes/${cls.id}/attendance`}
                className={cn(
                  'flex items-center justify-between rounded-control px-3 py-2 text-[13px] transition-colors',
                  cls.id === classId
                    ? 'bg-sidebar font-semibold text-ink'
                    : 'text-muted hover:bg-row-hover hover:text-ink',
                )}
              >
                <span className="truncate">{cls.subject}</span>
                <span className="shrink-0 text-[12px]">{cls.name}</span>
              </Link>
            ))}
          </div>
        </div>
      ) : null}
    </div>
  )
}

export function TeacherLayout() {
  const { user, memberships } = useAuth()
  const { classId } = useParams<{ classId?: string }>()
  const [settingsOpen, setSettingsOpen] = useState(false)

  const pendingJustifications = useTeacherJustificationRequests('PENDING')
  const pendingCount = pendingJustifications.data?.length

  const teacherMembership = memberships.find((m) => m.role === 'TEACHER')
  const roleLabel = teacherMembership
    ? `מורה · ${teacherMembership.institutionName}`
    : 'מורה'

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
          classId ? (
            <TeacherClassSecondarySidebar classId={classId} />
          ) : undefined
        }
        secondarySidebarLabel="ניווט כיתה"
      >
        {/* Mobile/Tablet inline class sub-nav when secondary sidebar is hidden below xl */}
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
      </AppShell>

      <AccountSettingsModal
        open={settingsOpen}
        onOpenChange={setSettingsOpen}
      />
    </>
  )
}

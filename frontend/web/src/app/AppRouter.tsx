import { lazy, Suspense, useState } from 'react'
import {
  BookOpen,
  Building2,
  Calendar,
  Loader2,
  Settings,
  ShieldCheck,
} from 'lucide-react'
import { Link, Navigate, Route, Routes } from 'react-router-dom'
import { AccountSettingsModal } from '@/features/auth/components/AccountSettingsModal'
import { Button, EmptyState, StatusBadge } from '@/shared/ui'
import { getRoleLabel } from '@/shared/utils/enums'
import { formatFullName } from '@/shared/utils/formatters'
import { useAuth } from './authContextValue'
import {
  RedirectIfAuthenticated,
  RequireAuth,
  RequirePlatformAdmin,
} from './RouteGuards'

const LoginPage = lazy(() =>
  import('@/features/auth/pages/LoginPage').then((m) => ({
    default: m.LoginPage,
  })),
)
const RegisterInstitutionPage = lazy(() =>
  import('@/features/auth/pages/RegisterInstitutionPage').then((m) => ({
    default: m.RegisterInstitutionPage,
  })),
)
const RegisterInstitutionConfirmationPage = lazy(() =>
  import('@/features/auth/pages/RegisterInstitutionConfirmationPage').then(
    (m) => ({
      default: m.RegisterInstitutionConfirmationPage,
    }),
  ),
)

const AdminLayout = lazy(() =>
  import('@/features/admin/AdminLayout').then((m) => ({
    default: m.AdminLayout,
  })),
)
const AdminInstitutionsPage = lazy(() =>
  import('@/features/admin/pages/AdminInstitutionsPage').then((m) => ({
    default: m.AdminInstitutionsPage,
  })),
)
const AdminRegistrationRequestsPage = lazy(() =>
  import('@/features/admin/pages/AdminRegistrationRequestsPage').then((m) => ({
    default: m.AdminRegistrationRequestsPage,
  })),
)
const AdminUsersPage = lazy(() =>
  import('@/features/admin/pages/AdminUsersPage').then((m) => ({
    default: m.AdminUsersPage,
  })),
)
const AdminUserDetailPage = lazy(() =>
  import('@/features/admin/pages/AdminUserDetailPage').then((m) => ({
    default: m.AdminUserDetailPage,
  })),
)

const StudentLayout = lazy(() =>
  import('@/features/student/StudentLayout').then((m) => ({
    default: m.StudentLayout,
  })),
)
const StudentWeeklySchedulePage = lazy(() =>
  import('@/features/student/pages/StudentWeeklySchedulePage').then((m) => ({
    default: m.StudentWeeklySchedulePage,
  })),
)
const StudentGradesPage = lazy(() =>
  import('@/features/student/pages/StudentGradesPage').then((m) => ({
    default: m.StudentGradesPage,
  })),
)
const StudentLessonEventsPage = lazy(() =>
  import('@/features/student/pages/StudentLessonEventsPage').then((m) => ({
    default: m.StudentLessonEventsPage,
  })),
)

const TeacherLayout = lazy(() =>
  import('@/features/teacher/TeacherLayout').then((m) => ({
    default: m.TeacherLayout,
  })),
)
const TeacherClassesPage = lazy(() =>
  import('@/features/teacher/pages/TeacherClassesPage').then((m) => ({
    default: m.TeacherClassesPage,
  })),
)
const TeacherClassAttendancePage = lazy(() =>
  import('@/features/teacher/pages/TeacherClassAttendancePage').then((m) => ({
    default: m.TeacherClassAttendancePage,
  })),
)
const TeacherAssessmentsPage = lazy(() =>
  import('@/features/teacher/pages/TeacherAssessmentsPage').then((m) => ({
    default: m.TeacherAssessmentsPage,
  })),
)
const TeacherGradeEntryPage = lazy(() =>
  import('@/features/teacher/pages/TeacherGradeEntryPage').then((m) => ({
    default: m.TeacherGradeEntryPage,
  })),
)
const TeacherJustificationsPage = lazy(() =>
  import('@/features/teacher/pages/TeacherJustificationsPage').then((m) => ({
    default: m.TeacherJustificationsPage,
  })),
)
const TeacherJustificationDetailPage = lazy(() =>
  import('@/features/teacher/pages/TeacherJustificationDetailPage').then(
    (m) => ({
      default: m.TeacherJustificationDetailPage,
    }),
  ),
)

function RouteFallback() {
  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas">
      <div className="flex flex-col items-center gap-3 text-muted">
        <Loader2
          size={26}
          strokeWidth={1.75}
          className="animate-spin text-primary"
          aria-hidden="true"
        />
        <span className="text-[14px]">טוען עמוד...</span>
      </div>
    </div>
  )
}

function resolveDefaultRoute(
  isPlatformAdmin: boolean,
  roles: readonly string[],
): string {
  if (isPlatformAdmin) return '/admin/institutions'
  if (roles.includes('TEACHER')) return '/teacher/classes'
  if (roles.includes('STUDENT')) return '/student/schedule'
  return '/portal'
}

function RootRedirect() {
  const { status, isPlatformAdmin, memberships } = useAuth()
  if (status === 'loading') {
    return null
  }
  if (status === 'authenticated') {
    const roles = memberships.map((m) => m.role)
    return (
      <Navigate to={resolveDefaultRoute(isPlatformAdmin, roles)} replace />
    )
  }
  return <Navigate to="/login" replace />
}

function PortalHubPage() {
  const { user, memberships, isPlatformAdmin, primaryRoleLabel, logout } =
    useAuth()
  const [settingsOpen, setSettingsOpen] = useState(false)

  const roles = new Set(memberships.map((m) => m.role))
  const canOpenTeacher = isPlatformAdmin || roles.has('TEACHER')
  const canOpenStudent = isPlatformAdmin || roles.has('STUDENT')

  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas px-6 py-12">
      <div className="flex w-full max-w-170 flex-col gap-6 rounded-modal border border-border-card bg-canvas p-8 shadow-card">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <h1 className="text-[24px] font-bold text-ink">
              שלום,{' '}
              {formatFullName(
                user?.firstName,
                user?.lastName,
                user?.email ?? 'משתמש',
              )}
            </h1>
            <p className="mt-1 text-[14px] text-muted">{primaryRoleLabel}</p>
          </div>

          <Button variant="secondary" onClick={() => setSettingsOpen(true)}>
            <Settings size={16} strokeWidth={1.75} aria-hidden="true" />
            הגדרות חשבון
          </Button>
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          {isPlatformAdmin ? (
            <Link
              to="/admin/institutions"
              className="flex flex-col gap-2 rounded-card border border-border-card bg-canvas p-4 transition-all hover:border-border-card-hover hover:bg-row-hover hover:shadow-card-hover"
            >
              <ShieldCheck
                size={22}
                strokeWidth={1.75}
                className="text-primary"
                aria-hidden="true"
              />
              <span className="text-[15px] font-semibold text-ink">
                פורטל ניהול מערכת
              </span>
              <span className="text-[12px] text-muted">
                מוסדות, בקשות הצטרפות ומשתמשים
              </span>
            </Link>
          ) : null}

          {canOpenTeacher ? (
            <Link
              to="/teacher/classes"
              className="flex flex-col gap-2 rounded-card border border-border-card bg-canvas p-4 transition-all hover:border-border-card-hover hover:bg-row-hover hover:shadow-card-hover"
            >
              <BookOpen
                size={22}
                strokeWidth={1.75}
                className="text-primary"
                aria-hidden="true"
              />
              <span className="text-[15px] font-semibold text-ink">
                פורטל מורה
              </span>
              <span className="text-[12px] text-muted">
                כיתות, נוכחות, ציונים ובקשות הצדקה
              </span>
            </Link>
          ) : null}

          {canOpenStudent ? (
            <Link
              to="/student/schedule"
              className="flex flex-col gap-2 rounded-card border border-border-card bg-canvas p-4 transition-all hover:border-border-card-hover hover:bg-row-hover hover:shadow-card-hover"
            >
              <Calendar
                size={22}
                strokeWidth={1.75}
                className="text-primary"
                aria-hidden="true"
              />
              <span className="text-[15px] font-semibold text-ink">
                פורטל תלמיד
              </span>
              <span className="text-[12px] text-muted">
                מערכת שעות, ציונים ואירועי שיעור
              </span>
            </Link>
          ) : null}
        </div>

        {memberships.length === 0 && !isPlatformAdmin ? (
          <EmptyState
            icon={Building2}
            title="אין שיוך פעיל למוסד"
            description="החשבון שלך מחובר אך אינו משויך כרגע למוסד פעיל במערכת."
          />
        ) : memberships.length > 0 ? (
          <div className="flex flex-col gap-2.5">
            <p className="text-[13px] font-semibold text-muted">
              המוסדות שלך ({memberships.length})
            </p>
            {memberships.map((membership) => (
              <div
                key={`${membership.institutionId}-${membership.role}`}
                className="flex items-center justify-between gap-3 rounded-card border border-border-shell bg-sidebar px-4 py-3"
              >
                <span className="text-[15px] font-medium text-ink">
                  {membership.institutionName}
                </span>
                <StatusBadge
                  tone="info"
                  label={getRoleLabel(membership.role)}
                />
              </div>
            ))}
          </div>
        ) : null}

        <div className="flex items-center justify-end border-t border-border-divider pt-4">
          <Button variant="ghost" onClick={() => void logout()}>
            התנתקות
          </Button>
        </div>
      </div>

      <AccountSettingsModal
        open={settingsOpen}
        onOpenChange={setSettingsOpen}
      />
    </div>
  )
}

export function AppRouter() {
  return (
    <Suspense fallback={<RouteFallback />}>
      <Routes>
        <Route path="/" element={<RootRedirect />} />

        {/* Public Auth & Onboarding */}
        <Route element={<RedirectIfAuthenticated />}>
          <Route path="/login" element={<LoginPage />} />
        </Route>
        <Route
          path="/register-institution"
          element={<RegisterInstitutionPage />}
        />
        <Route
          path="/register-institution/confirmation"
          element={<RegisterInstitutionConfirmationPage />}
        />

        {/* Authenticated Routes */}
        <Route element={<RequireAuth />}>
          <Route path="/portal" element={<PortalHubPage />} />

          {/* Student Portal */}
          <Route path="/student" element={<StudentLayout />}>
            <Route
              index
              element={<Navigate to="/student/schedule" replace />}
            />
            <Route path="schedule" element={<StudentWeeklySchedulePage />} />
            <Route path="grades" element={<StudentGradesPage />} />
            <Route path="events" element={<StudentLessonEventsPage />} />
          </Route>

          {/* Teacher Portal */}
          <Route path="/teacher" element={<TeacherLayout />}>
            <Route
              index
              element={<Navigate to="/teacher/classes" replace />}
            />
            <Route path="classes" element={<TeacherClassesPage />} />
            <Route
              path="classes/:classId/attendance"
              element={<TeacherClassAttendancePage />}
            />
            <Route
              path="classes/:classId/assessments"
              element={<TeacherAssessmentsPage />}
            />
            <Route
              path="classes/:classId/assessments/:assessmentId"
              element={<TeacherGradeEntryPage />}
            />
            <Route
              path="justifications"
              element={<TeacherJustificationsPage />}
            />
            <Route
              path="justifications/:offeringId/:requestId"
              element={<TeacherJustificationDetailPage />}
            />
          </Route>

          {/* Platform Admin Portal */}
          <Route element={<RequirePlatformAdmin />}>
            <Route path="/admin" element={<AdminLayout />}>
              <Route
                index
                element={<Navigate to="/admin/institutions" replace />}
              />
              <Route path="institutions" element={<AdminInstitutionsPage />} />
              <Route
                path="requests"
                element={<AdminRegistrationRequestsPage />}
              />
              <Route path="users" element={<AdminUsersPage />} />
              <Route path="users/:userId" element={<AdminUserDetailPage />} />
            </Route>
          </Route>
        </Route>

        <Route path="*" element={<RootRedirect />} />
      </Routes>
    </Suspense>
  )
}

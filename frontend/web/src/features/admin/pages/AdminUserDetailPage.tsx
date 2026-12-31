import { useState } from 'react'
import { Building2, ShieldCheck, ShieldOff } from 'lucide-react'
import { Link, useLocation, useParams } from 'react-router-dom'
import { useAuth } from '@/app/authContextValue'
import {
  useAdminUserInstitutions,
  useUpdatePlatformRole,
} from '@/features/admin/queries'
import type { AdminUserSummaryResponse } from '@/features/admin/types'
import { getErrorMessage } from '@/shared/api'
import {
  AlertBanner,
  Button,
  EmptyState,
  Skeleton,
  StatusBadge,
} from '@/shared/ui'
import { getRoleLabel } from '@/shared/utils/enums'
import {
  formatDate,
  formatFullName,
  getInitials,
  isAssignmentActive,
} from '@/shared/utils/formatters'

interface UserDetailLocationState {
  user?: AdminUserSummaryResponse
}

export function AdminUserDetailPage() {
  const { userId = '' } = useParams<{ userId: string }>()
  const location = useLocation()
  const { user: currentUser } = useAuth()

  const state = location.state as UserDetailLocationState | null
  const summary = state?.user?.userId === userId ? state.user : null

  const institutionsQuery = useAdminUserInstitutions(userId)
  const platformRoleMutation = useUpdatePlatformRole(userId)

  const [roleFeedback, setRoleFeedback] = useState<{
    tone: 'success' | 'error'
    message: string
  } | null>(null)
  const [pendingAction, setPendingAction] = useState<
    'GRANT' | 'REVOKE' | null
  >(null)

  const isSelf = Boolean(currentUser?.id && currentUser.id === userId)
  const displayName = summary
    ? formatFullName(summary.firstName, summary.lastName, summary.email)
    : `משתמש (${userId.slice(0, 8)}…)`
  const initials = summary
    ? getInitials(summary.firstName, summary.lastName, summary.email)
    : '?'

  const assignments = institutionsQuery.data?.assignments ?? []

  const handlePlatformRoleUpdate = async (
    nextRole: 'PLATFORM_ADMIN' | null,
  ) => {
    setRoleFeedback(null)
    setPendingAction(nextRole ? 'GRANT' : 'REVOKE')
    try {
      // Backend requires explicit `{ role: null }` (JsonRequired) when revoking.
      await platformRoleMutation.mutateAsync({ role: nextRole })
      setRoleFeedback({
        tone: 'success',
        message: nextRole
          ? 'הרשאת מנהל מערכת (PLATFORM_ADMIN) הוענקה בהצלחה ואסימון האבטחה רוענן.'
          : 'הרשאת מנהל מערכת (PLATFORM_ADMIN) הוסרה בהצלחה ואסימון האבטחה רוענן.',
      })
    } catch (error) {
      setRoleFeedback({
        tone: 'error',
        message: getErrorMessage(error),
      })
    } finally {
      setPendingAction(null)
    }
  }

  return (
    <div className="flex flex-col gap-6">
      {/* Breadcrumb */}
      <nav
        aria-label="פירורי לחם"
        className="flex items-center gap-2 text-[14px] text-muted"
      >
        <Link
          to="/admin/users"
          className="transition-colors hover:text-ink hover:underline"
        >
          משתמשי המערכת
        </Link>
        <span aria-hidden="true">/</span>
        <span className="font-medium text-ink">{displayName}</span>
      </nav>

      {/* User Identity Card */}
      <section className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-border-shell bg-sidebar p-6">
        <div className="flex min-w-0 items-center gap-4">
          <div
            className="flex size-14 shrink-0 items-center justify-center rounded-full bg-status-info-bg text-[18px] font-bold text-status-info-text"
            aria-hidden="true"
          >
            {initials}
          </div>
          <div className="min-w-0">
            <h1 className="truncate text-[24px] leading-tight font-bold text-ink">
              {displayName}
            </h1>
            {summary ? (
              <p className="mt-1 text-[14px] text-muted">
                <span dir="ltr">{summary.email}</span>
                <span className="mx-2">·</span>
                <span>הצטרפות: {formatDate(summary.createdAt)}</span>
              </p>
            ) : (
              <p className="mt-1 text-[13px] text-muted" dir="ltr">
                {userId}
              </p>
            )}
          </div>
        </div>

        {summary ? (
          <StatusBadge
            tone={summary.isActivated ? 'active' : 'pending'}
            label={summary.isActivated ? 'חשבון פעיל' : 'ממתין להפעלה'}
            withDot
          />
        ) : null}
      </section>

      {/* Platform Role Management Card */}
      <section className="flex flex-col gap-4 rounded-card border border-border-shell bg-canvas p-6">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="min-w-0 flex-1">
            <h2 className="text-[18px] font-semibold text-ink">
              הרשאת מנהל מערכת (PLATFORM_ADMIN)
            </h2>
            <p className="mt-1.5 text-[14px] leading-relaxed text-muted">
              הענקה או הסרה של הרשאת מנהל מערכת מרעננת מיידית את אסימון האבטחה
              של המשתמש ומנתקת חיבורים קיימים.
            </p>
            <p className="mt-1 text-[13px] text-placeholder">
              הגנת מערכת: לא ניתן להסיר הרשאה לעצמך או למנהל המערכת הפעיל
              האחרון.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <Button
              variant="primary"
              loading={pendingAction === 'GRANT'}
              disabled={platformRoleMutation.isPending}
              onClick={() => void handlePlatformRoleUpdate('PLATFORM_ADMIN')}
            >
              <ShieldCheck size={16} strokeWidth={1.75} aria-hidden="true" />
              הענקת הרשאת מנהל מערכת
            </Button>

            <Button
              variant="danger"
              loading={pendingAction === 'REVOKE'}
              disabled={isSelf || platformRoleMutation.isPending}
              title={
                isSelf
                  ? 'לא ניתן להסיר את הרשאת מנהל המערכת של עצמך'
                  : undefined
              }
              onClick={() => void handlePlatformRoleUpdate(null)}
            >
              <ShieldOff size={16} strokeWidth={1.75} aria-hidden="true" />
              הסרת הרשאת מנהל מערכת
            </Button>
          </div>
        </div>

        {isSelf ? (
          <AlertBanner tone="info">
            זהו החשבון המחובר כעת — אפשרות הסרת הרשאת מנהל המערכת מושבתת כדי
            למנוע נעילה עצמית.
          </AlertBanner>
        ) : null}

        {roleFeedback ? (
          <AlertBanner tone={roleFeedback.tone}>
            {roleFeedback.message}
          </AlertBanner>
        ) : null}
      </section>

      {/* Institution Assignments Card */}
      <section className="flex flex-col gap-4 rounded-card border border-border-shell bg-canvas p-6">
        <div>
          <h2 className="text-[18px] font-semibold text-ink">
            שיוכים למוסדות חינוך ({assignments.length})
          </h2>
          <p className="mt-1 text-[13px] text-muted">
            היסטוריית השיוכים המלאה של המשתמש בכלל המוסדות — פעילים והיסטוריים
          </p>
        </div>

        {institutionsQuery.isError ? (
          <AlertBanner
            tone="error"
            title="שגיאה בטעינת שיוכי המוסדות"
            action={
              <Button
                variant="secondary"
                size="sm"
                onClick={() => void institutionsQuery.refetch()}
              >
                נסה שוב
              </Button>
            }
          >
            {getErrorMessage(institutionsQuery.error)}
          </AlertBanner>
        ) : institutionsQuery.isPending ? (
          <div className="flex flex-col gap-2.5">
            {Array.from({ length: 3 }, (_, index) => (
              <Skeleton key={index} className="h-12 w-full rounded-control" />
            ))}
          </div>
        ) : assignments.length === 0 ? (
          <EmptyState
            icon={Building2}
            title="אין שיוכים למוסדות חינוך"
            description="למשתמש זה אין כרגע שיוכים פעילים או היסטוריים למוסדות במערכת."
          />
        ) : (
          <div className="overflow-x-auto">
            <div className="min-w-140">
              <div className="grid grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)_minmax(0,0.9fr)_minmax(0,1fr)] items-center gap-4 rounded-md border border-border-shell bg-sidebar px-4 py-2.5 text-[13px] font-semibold text-muted">
                <span>מוסד חינוך</span>
                <span>תפקיד</span>
                <span>תאריך התחלה</span>
                <span>תוקף / סטטוס</span>
              </div>

              <div className="divide-y divide-border-divider">
                {assignments.map((assignment) => {
                  const active = isAssignmentActive(assignment.validTo)
                  const isAdminRole =
                    assignment.role === 'INSTITUTION_ADMIN' ||
                    assignment.role === 'INSTITUTION_MANAGER'

                  return (
                    <div
                      key={`${assignment.institutionId}-${assignment.role}-${assignment.validFrom}`}
                      className="grid grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)_minmax(0,0.9fr)_minmax(0,1fr)] items-center gap-4 px-4 py-3.5"
                    >
                      <span
                        className={
                          active
                            ? 'truncate text-[15px] font-medium text-ink'
                            : 'truncate text-[15px] font-medium text-muted'
                        }
                      >
                        {assignment.institutionName}
                      </span>

                      <div>
                        <StatusBadge
                          tone={isAdminRole ? 'info' : 'archived'}
                          label={getRoleLabel(assignment.role)}
                        />
                      </div>

                      <span className="text-[14px] text-muted">
                        {formatDate(assignment.validFrom)}
                      </span>

                      <div>
                        <StatusBadge
                          tone={active ? 'active' : 'archived'}
                          label={
                            active
                              ? 'פעיל כעת'
                              : `${formatDate(assignment.validTo)} · הסתיים`
                          }
                        />
                      </div>
                    </div>
                  )
                })}
              </div>
            </div>
          </div>
        )}
      </section>
    </div>
  )
}

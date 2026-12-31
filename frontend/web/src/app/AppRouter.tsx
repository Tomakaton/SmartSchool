import { useState } from 'react'
import { Building2, Settings } from 'lucide-react'
import { Navigate, Route, Routes } from 'react-router-dom'
import { AdminLayout } from '@/features/admin/AdminLayout'
import { AdminInstitutionsPage } from '@/features/admin/pages/AdminInstitutionsPage'
import { AdminRegistrationRequestsPage } from '@/features/admin/pages/AdminRegistrationRequestsPage'
import { AdminUserDetailPage } from '@/features/admin/pages/AdminUserDetailPage'
import { AdminUsersPage } from '@/features/admin/pages/AdminUsersPage'
import { AccountSettingsModal } from '@/features/auth/components/AccountSettingsModal'
import { LoginPage } from '@/features/auth/pages/LoginPage'
import { RegisterInstitutionConfirmationPage } from '@/features/auth/pages/RegisterInstitutionConfirmationPage'
import { RegisterInstitutionPage } from '@/features/auth/pages/RegisterInstitutionPage'
import { Button, EmptyState, StatusBadge } from '@/shared/ui'
import { getRoleLabel } from '@/shared/utils/enums'
import { formatFullName } from '@/shared/utils/formatters'
import { useAuth } from './authContextValue'
import {
  RedirectIfAuthenticated,
  RequireAuth,
  RequirePlatformAdmin,
} from './RouteGuards'

function RootRedirect() {
  const { status, isPlatformAdmin } = useAuth()
  if (status === 'loading') {
    return null
  }
  if (status === 'authenticated') {
    return (
      <Navigate
        to={isPlatformAdmin ? '/admin/institutions' : '/portal'}
        replace
      />
    )
  }
  return <Navigate to="/login" replace />
}

function AuthenticatedPortalPlaceholder() {
  const { user, memberships, primaryRoleLabel, logout } = useAuth()
  const [settingsOpen, setSettingsOpen] = useState(false)

  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas px-6 py-12">
      <div className="flex w-full max-w-140 flex-col gap-6 rounded-modal border border-border-card bg-canvas p-8 shadow-card">
        <div className="flex items-start justify-between gap-4">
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

        {memberships.length === 0 ? (
          <EmptyState
            icon={Building2}
            title="אין שיוך פעיל למוסד"
            description="החשבון שלך מחובר אך אינו משויך כרגע למוסד פעיל במערכת."
          />
        ) : (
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
        )}

        <div className="flex items-center justify-between border-t border-border-divider pt-4">
          <p className="text-[13px] text-muted">
            פורטלי תלמיד ומורה יתווספו בשלב הבא.
          </p>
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
        <Route path="/portal" element={<AuthenticatedPortalPlaceholder />} />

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
  )
}

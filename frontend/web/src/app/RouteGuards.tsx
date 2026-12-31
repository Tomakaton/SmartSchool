import { Loader2, ShieldAlert } from 'lucide-react'
import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { Button } from '@/shared/ui'
import { useAuth } from './authContextValue'

function FullScreenSpinner() {
  return (
    <div className="flex min-h-dvh items-center justify-center bg-canvas">
      <div className="flex flex-col items-center gap-3 text-muted">
        <Loader2
          size={28}
          strokeWidth={1.75}
          className="animate-spin text-primary"
          aria-hidden="true"
        />
        <span className="text-[14px]">טוען נתוני משתמש...</span>
      </div>
    </div>
  )
}

export function RequireAuth() {
  const { status } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <FullScreenSpinner />
  }

  if (status === 'unauthenticated') {
    return <Navigate to="/login" state={{ from: location }} replace />
  }

  return <Outlet />
}

export function RequirePlatformAdmin() {
  const { status, isPlatformAdmin, logout } = useAuth()

  if (status === 'loading') {
    return <FullScreenSpinner />
  }

  if (!isPlatformAdmin) {
    return (
      <div className="flex min-h-dvh items-center justify-center bg-canvas px-6">
        <div className="flex max-w-110 flex-col items-center rounded-modal border border-border-card bg-canvas p-8 text-center shadow-card">
          <div className="mb-4 flex size-14 items-center justify-center rounded-full bg-danger-bg text-danger-text">
            <ShieldAlert size={26} strokeWidth={1.75} aria-hidden="true" />
          </div>
          <h1 className="text-[22px] font-bold text-ink">
            אין הרשאת גישה לאזור זה
          </h1>
          <p className="mt-2 text-[14px] leading-relaxed text-muted">
            עמוד זה זמין למנהלי מערכת בלבד. אם לדעתך מדובר בטעות, יש לפנות
            למנהל הפלטפורמה.
          </p>
          <div className="mt-6 flex items-center gap-3">
            <Button variant="secondary" onClick={() => void logout()}>
              התנתקות והחלפת משתמש
            </Button>
          </div>
        </div>
      </div>
    )
  }

  return <Outlet />
}

export function RedirectIfAuthenticated() {
  const { status, isPlatformAdmin } = useAuth()

  if (status === 'loading') {
    return <FullScreenSpinner />
  }

  if (status === 'authenticated') {
    return (
      <Navigate
        to={isPlatformAdmin ? '/admin/institutions' : '/portal'}
        replace
      />
    )
  }

  return <Outlet />
}

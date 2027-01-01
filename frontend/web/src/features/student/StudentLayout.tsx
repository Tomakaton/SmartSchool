import { useState } from 'react'
import { Calendar, CheckSquare, ClipboardList, GraduationCap } from 'lucide-react'
import { Link, Outlet } from 'react-router-dom'
import { useAuth } from '@/app/authContextValue'
import { AccountSettingsModal } from '@/features/auth/components/AccountSettingsModal'
import { useStudentScope } from '@/features/student/useStudentScope'
import { AppShell, type NavItemConfig } from '@/shared/layout'
import { EmptyState } from '@/shared/ui'
import { formatFullName } from '@/shared/utils/formatters'

const STUDENT_NAV_ITEMS: readonly NavItemConfig[] = [
  {
    id: 'schedule',
    label: 'מערכת שעות',
    to: '/student/schedule',
    icon: Calendar,
  },
  {
    id: 'grades',
    label: 'ציונים',
    to: '/student/grades',
    icon: CheckSquare,
  },
  {
    id: 'events',
    label: 'אירועי שיעור',
    to: '/student/events',
    icon: ClipboardList,
  },
]

export function StudentLayout() {
  const { user } = useAuth()
  const { scope, institutionName } = useStudentScope()
  const [settingsOpen, setSettingsOpen] = useState(false)

  const roleLabel = institutionName ? `תלמיד · ${institutionName}` : 'תלמיד'

  return (
    <>
      <AppShell
        user={{
          fullName: formatFullName(
            user?.firstName,
            user?.lastName,
            user?.email ?? 'תלמיד',
          ),
          roleLabel,
        }}
        navItems={STUDENT_NAV_ITEMS}
        onProfileClick={() => setSettingsOpen(true)}
      >
        {scope ? (
          <Outlet />
        ) : (
          <EmptyState
            icon={GraduationCap}
            title="לא נמצא שיוך תלמיד פעיל"
            description="לחשבון זה אין כרגע שיוך תלמיד למוסד לימודים. ניתן לחזור למסך הבית או לפנות למנהל המוסד."
            action={
              <Link
                to="/portal"
                className="inline-flex h-9.5 items-center justify-center rounded-control border border-border-input bg-canvas px-4 text-[14px] font-medium text-ink transition-colors hover:bg-row-hover"
              >
                חזרה לפורטל
              </Link>
            }
          />
        )}
      </AppShell>

      <AccountSettingsModal
        open={settingsOpen}
        onOpenChange={setSettingsOpen}
      />
    </>
  )
}

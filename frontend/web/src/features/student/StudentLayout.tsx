import { useState } from 'react'
import { Calendar, CheckSquare, ClipboardList } from 'lucide-react'
import { Outlet } from 'react-router-dom'
import { useAuth } from '@/app/authContextValue'
import { AccountSettingsModal } from '@/features/auth/components/AccountSettingsModal'
import { AppShell, type NavItemConfig } from '@/shared/layout'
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
  const { user, memberships } = useAuth()
  const [settingsOpen, setSettingsOpen] = useState(false)

  const studentMembership = memberships.find((m) => m.role === 'STUDENT')
  const roleLabel = studentMembership
    ? `תלמיד · ${studentMembership.institutionName}`
    : 'תלמיד'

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
        <Outlet />
      </AppShell>

      <AccountSettingsModal
        open={settingsOpen}
        onOpenChange={setSettingsOpen}
      />
    </>
  )
}

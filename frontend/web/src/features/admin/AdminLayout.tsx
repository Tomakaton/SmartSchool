import { useState } from 'react'
import { Building2, Inbox, Users } from 'lucide-react'
import { Outlet } from 'react-router-dom'
import { useAuth } from '@/app/authContextValue'
import { AccountSettingsModal } from '@/features/auth/components/AccountSettingsModal'
import { AppShell, type NavItemConfig } from '@/shared/layout'
import { formatFullName } from '@/shared/utils/formatters'
import { useAdminRegistrationRequestCounts } from './queries'

export function AdminLayout() {
  const { user, primaryRoleLabel } = useAuth()
  const [settingsOpen, setSettingsOpen] = useState(false)
  const requestCounts = useAdminRegistrationRequestCounts()

  const navItems: NavItemConfig[] = [
    {
      id: 'institutions',
      label: 'מוסדות חינוך',
      to: '/admin/institutions',
      icon: Building2,
    },
    {
      id: 'requests',
      label: 'בקשות הצטרפות',
      to: '/admin/requests',
      icon: Inbox,
      badgeCount: requestCounts.isLoaded ? requestCounts.pending : undefined,
    },
    {
      id: 'users',
      label: 'משתמשי המערכת',
      to: '/admin/users',
      icon: Users,
    },
  ]

  return (
    <>
      <AppShell
        user={{
          fullName: formatFullName(
            user?.firstName,
            user?.lastName,
            user?.email ?? 'מנהל מערכת',
          ),
          roleLabel: primaryRoleLabel,
        }}
        navItems={navItems}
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

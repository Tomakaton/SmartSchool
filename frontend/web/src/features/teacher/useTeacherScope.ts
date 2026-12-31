import { useMemo } from 'react'
import { useAuth } from '@/app/authContextValue'
import type { TeacherScope } from './types'

export function useTeacherScope(): {
  scope: TeacherScope | null
  institutionName: string | null
} {
  const { user, memberships } = useAuth()

  return useMemo(() => {
    const teacherMembership = memberships.find((m) => m.role === 'TEACHER')
    if (!user?.id || !teacherMembership) {
      return { scope: null, institutionName: null }
    }
    return {
      scope: {
        institutionId: teacherMembership.institutionId,
        teacherId: user.id,
      },
      institutionName: teacherMembership.institutionName,
    }
  }, [user, memberships])
}
